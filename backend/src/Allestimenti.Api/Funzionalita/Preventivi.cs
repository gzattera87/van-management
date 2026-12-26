using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione/preventivi: elenco, scheda e bozza.</summary>
public static partial class PreventiviEndpoints
{
    private const string SolaLettura = "Solo la bozza si può modificare: per cambiarlo crea una revisione";
    private const string Cambiato = "Il preventivo è cambiato nel frattempo: ricaricalo";
    private const int GiorniValidita = 30;
    private const decimal ImportoMassimo = 9_999_999_999.99m;

    private static readonly Ordinamenti<Preventivo> Ordinamenti = new Ordinamenti<Preventivo>(x => x.Id)
        .Campo("numero", x => x.Anno * 1_000_000L + x.Numero * 100L + x.Revisione)
        .Campo("data", x => x.Data)
        .Campo("validoFino", x => x.ValidoFino)
        .Campo("totale", x => x.Totale);

    public static void MapPreventivi(this RouteGroupBuilder g)
    {
        g.MapGet("/", ElencoAsync);
        g.MapGet("/riga", RigaAsync);
        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock,
                CancellationToken ct) =>
            await SchedaAsync(db, id, azienda.Id, clock, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/", CreaAsync).Valida<PreventivoRequest>();
        g.MapPut("/{id:int}", SalvaAsync).Valida<PreventivoRequest>();
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.Preventivi.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Stato != StatoPreventivo.Bozza) return Esiti.Conflitto("Si elimina solo una bozza");
            db.Preventivi.Remove(x);
            return await db.SalvaOConflittoAsync(Cambiato, ct) ?? Results.NoContent();
        });
        MapAzioni(g);
    }

    /// <param name="stato">Uno stato salvato oppure "Scaduto"; senza, tutti tranne i superati.</param>
    /// <param name="scadeEntro">Solo gli inviati con validità fino a questa data.</param>
    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] string? stato,
        [FromQuery] int? soggettoId, [FromQuery] int? veicoloId, [FromQuery] DateOnly? scadeEntro,
        AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var q = db.Preventivi.AsNoTracking();
        if (stato is null) q = q.Where(x => x.Stato != StatoPreventivo.Superato);
        else if (stato == "Scaduto") q = q.Where(x => x.Stato == StatoPreventivo.Inviato && x.ValidoFino < oggi);
        else if (Enum.TryParse<StatoPreventivo>(stato, out var s) && Enum.IsDefined(s)) q = q.Where(x => x.Stato == s);
        else return Esiti.Campo("stato", "Stato non riconosciuto");
        if (soggettoId is { } cliente) q = q.Where(x => x.SoggettoId == cliente);
        if (veicoloId is { } veicolo) q = q.Where(x => x.VeicoloId == veicolo);
        if (scadeEntro is { } entro) q = q.Where(x => x.Stato == StatoPreventivo.Inviato && x.ValidoFino <= entro);

        // Il testo cerca nell'oggetto e nel cliente; un numero anche nel numero del preventivo.
        var numero = int.TryParse(p.Q?.Trim(), out var n) ? n : (int?)null;
        q = q.CercaOAnche(p.Q,
            modello => x => x.Numero == numero || db.Soggetti.Any(s => s.Id == x.SoggettoId && EF.Functions.ILike(
                AllestimentiDbContext.SenzaAccenti(s.NomeCompleto), AllestimentiDbContext.SenzaAccenti(modello), @"\")),
            x => x.Oggetto);

        return await q.PaginaAsync(p with { Ordina = p.Ordina ?? "-numero" }, Ordinamenti, x => new PreventivoElencoDto(
            x.Id, x.Anno, x.Numero, x.Revisione, x.Stato, x.Stato == StatoPreventivo.Inviato && x.ValidoFino < oggi,
            x.Rapido, x.Data, x.ValidoFino, x.SoggettoId,
            db.Soggetti.Where(s => s.Id == x.SoggettoId).Select(s => s.NomeCompleto).First(),
            db.Veicoli.Where(v => v.Id == x.VeicoloId).Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio))
                .FirstOrDefault(),
            x.Oggetto, x.Totale), ct);
    }

    // --- Copia dei valori dalle anagrafiche ---

    private static async Task<IResult> RigaAsync([FromQuery] int? articoloId, [FromQuery] int? tipoLavorazioneId,
        [FromQuery] int? listinoId, AllestimentiDbContext db, CancellationToken ct)
    {
        if (articoloId is { } a)
        {
            if (await PropostaArticoloAsync(db, a, null, ct) is not { } x) return Results.NotFound();
            var prezzi = await PrezziVendita.CaricaAsync(db, listinoId, [a], ct);
            return Results.Ok(x with { PrezzoUnitario = prezzi[a] });
        }
        if (tipoLavorazioneId is { } t)
            return await PropostaLavorazioneAsync(db, t, ct) is { } y ? Results.Ok(y) : Results.NotFound();
        return Esiti.Campo("articoloId", "Indica un articolo o una lavorazione");
    }

    /// <param name="distintaId">La versione da collegare; null = quella attiva.</param>
    /// <returns>Null se l'articolo non è dell'azienda o la distinta non è sua.</returns>
    private static async Task<RigaPropostaDto?> PropostaArticoloAsync(AllestimentiDbContext db, int articoloId,
        int? distintaId, CancellationToken ct)
    {
        var a = await db.Articoli.AsNoTracking().FirstOrDefaultAsync(x => x.Id == articoloId, ct);
        if (a is null) return null;
        var unita = await db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).FirstAsync(ct);
        var aliquota = await db.AliquoteIva.AsNoTracking().FirstAsync(x => x.Id == a.AliquotaIvaId, ct);
        var costo = a.Costo;

        var distinte = db.DistinteBase.AsNoTracking().Include(d => d.Righe).Include(d => d.Fasi)
            .Where(d => d.ArticoloId == a.Id);
        var distinta = distintaId is { } richiesta
            ? await distinte.FirstOrDefaultAsync(d => d.Id == richiesta, ct)
            : a.Tipo == TipoArticolo.Assieme
                ? await distinte.FirstOrDefaultAsync(d => d.Stato == StatoDistinta.Attiva, ct)
                : null;
        if (distintaId is not null && distinta is null) return null;
        if (distinta is not null)
        {
            // Un costo parziale renderebbe il margine troppo ottimista: meglio dichiararlo sconosciuto.
            var (calcolo, _) = await DistinteBaseEndpoints.CalcolaAsync(db, distinta, ct);
            costo = calcolo.SenzaCosto.Count == 0 ? calcolo.Costo : null;
        }
        return new RigaPropostaDto(TipoRiga.Articolo, a.Id, distinta?.Id, null, a.Codice, a.Descrizione, unita,
            a.PrezzoListino, costo, aliquota.Id, aliquota.Percentuale, aliquota.Natura);
    }

    private static async Task<RigaPropostaDto?> PropostaLavorazioneAsync(AllestimentiDbContext db, int id,
        CancellationToken ct)
    {
        var t = await db.TipiLavorazione.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return null;
        var aliquota = await db.AliquoteIva.AsNoTracking().FirstAsync(x => x.Id == t.AliquotaIvaId, ct);
        return new RigaPropostaDto(TipoRiga.Manodopera, null, null, t.Id, null, t.Nome, "h", t.TariffaOraria,
            t.CostoOrarioStandard, aliquota.Id, aliquota.Percentuale, aliquota.Natura);
    }

    // --- Creazione e salvataggio della bozza ---

    private static async Task<IResult> CreaAsync(PreventivoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var x = new Preventivo();
        x.Data = req.Data ?? await db.OggiAsync(azienda.Id, clock, ct);
        x.ValidoFino = req.ValidoFino ?? x.Data.AddDays(GiorniValidita);
        if (await ApplicaAsync(x, req, db, ct) is { } errore) return errore;
        x.Firma(ctx, true);

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        await NumeraAsync(x, db, azienda.Id, ct);
        db.Preventivi.Add(x);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, x.Id, azienda.Id, clock, ct));
    }

    private static async Task NumeraAsync(Preventivo x, AllestimentiDbContext db, int aziendaId, CancellationToken ct)
    {
        x.Anno = (short)x.Data.Year;
        x.Numero = await db.ProssimoNumeroAsync(aziendaId, TipoDocumento.Preventivo, x.Anno, ct);
    }

    private static async Task<IResult> SalvaAsync(int id, PreventivoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoPreventivo.Bozza) return Esiti.Conflitto(SolaLettura);
        var voce = db.Entry(x);
        if (voce.Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiato);

        x.Data = req.Data ?? x.Data;
        x.ValidoFino = req.ValidoFino ?? x.ValidoFino;
        if (await ApplicaAsync(x, req, db, ct) is { } errore) return errore;
        x.Firma(ctx, false);
        // La testata si riscrive anche se cambiano solo le righe: così xmin avanza sempre.
        voce.Property(p => p.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static Task<Preventivo?> CaricaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => db.Preventivi.Include(p => p.Sezioni).ThenInclude(s => s.Righe).AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    private static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>
    /// Scrive la richiesta sul preventivo: controlla i riferimenti, copia i valori mancanti delle righe nuove e
    /// ricalcola i totali. Le righe e sezioni con id già presente si aggiornano, le altre si sostituiscono.
    /// </summary>
    private static async Task<IResult?> ApplicaAsync(Preventivo x, PreventivoRequest req, AllestimentiDbContext db,
        CancellationToken ct)
    {
        if (x.ValidoFino < x.Data) return Esiti.Campo("validoFino", "La validità non può finire prima della data");
        if (await db.VerificaListinoAsync(req.ListinoId, x.ListinoId, ct) is { } nonValido) return nonValido;
        var prezzi = await PrezziVendita.CaricaAsync(db, req.ListinoId,
            [.. (req.Sezioni ?? []).SelectMany(s => s.Righe).Where(r => r.Tipo == TipoRiga.Articolo)
                .Select(r => r.ArticoloId).OfType<int>().Distinct()], ct);
        var (commessa, vincolo) = await VincoliVarianteAsync(x, req, db, ct);
        if (vincolo is not null) return vincolo;
        // Una variante ha sempre cliente e veicolo della sua commessa.
        if (commessa is not null) req = req with { SoggettoId = commessa.SoggettoId, VeicoloId = commessa.VeicoloId };
        else
        {
            if (!await db.Soggetti.AnyAsync(s => s.Id == req.SoggettoId && s.StatoCliente != null
                    && (s.Attivo || s.Id == x.SoggettoId), ct))
                return Esiti.Campo("soggettoId", "Cliente non valido");
            if (req.VeicoloId is { } veicolo
                && !await db.Veicoli.AnyAsync(v => v.Id == veicolo && (v.Attivo || v.Id == x.VeicoloId), ct))
                return Esiti.Campo("veicoloId", "Veicolo non valido");
        }

        var sezioniPrima = x.Sezioni.ToDictionary(s => s.Id);
        var righePrima = x.Sezioni.SelectMany(s => s.Righe).ToDictionary(r => r.Id);
        var articoliUsati = righePrima.Values.Select(r => r.ArticoloId).ToHashSet();
        var lavorazioniUsate = righePrima.Values.Select(r => r.TipoLavorazioneId).ToHashSet();
        var aliquoteUsate = righePrima.Values.Select(r => r.AliquotaIvaId).ToHashSet();
        var aliquote = await db.AliquoteIva.AsNoTracking().ToDictionaryAsync(a => a.Id, ct);
        var predefinita = aliquote.Values.FirstOrDefault(a => a.Predefinita);

        var sezioni = new List<SezionePreventivo>();
        var richieste = req.Sezioni ?? [];
        for (var i = 0; i < richieste.Count; i++)
        {
            var s = richieste[i];
            // Remove: un id ripetuto nella richiesta vale una volta sola, poi è una sezione nuova.
            var sezione = s.Id is { } sid && sezioniPrima.Remove(sid, out var trovata) ? trovata : new SezionePreventivo();
            sezione.Titolo = req.Rapido ? null : Pulito(s.Titolo);
            sezione.Facoltativa = s.Facoltativa;
            sezione.Selezionata = s.Facoltativa && s.Selezionata;
            sezione.Ordine = (short)i;

            var righe = new List<RigaPreventivo>();
            for (var j = 0; j < s.Righe.Count; j++)
            {
                var r = s.Righe[j];
                string Campo(string nome) => $"sezioni[{i}].righe[{j}].{nome}";
                var riga = r.Id is { } rid && righePrima.Remove(rid, out var vecchia) ? vecchia : new RigaPreventivo();
                var nuova = riga.Id == 0 || riga.Tipo != r.Tipo
                    || r.Tipo == TipoRiga.Articolo && riga.ArticoloId != r.ArticoloId
                    || r.Tipo == TipoRiga.Manodopera && riga.TipoLavorazioneId != r.TipoLavorazioneId;

                RigaPropostaDto? proposta = null;
                if (r.Tipo == TipoRiga.Articolo && nuova)
                {
                    if (!articoliUsati.Contains(r.ArticoloId)
                        && !await db.Articoli.AnyAsync(a => a.Id == r.ArticoloId && a.Attivo, ct))
                        return Esiti.Campo(Campo("articoloId"), "Articolo non valido");
                    proposta = await PropostaArticoloAsync(db, r.ArticoloId!.Value, r.DistintaBaseId, ct);
                    if (proposta is null) return Esiti.Campo(Campo("articoloId"), "Articolo o distinta non validi");
                    proposta = proposta with { PrezzoUnitario = prezzi[r.ArticoloId!.Value] };
                }
                else if (r.Tipo == TipoRiga.Manodopera && nuova)
                {
                    if (!lavorazioniUsate.Contains(r.TipoLavorazioneId)
                        && !await db.TipiLavorazione.AnyAsync(t => t.Id == r.TipoLavorazioneId && t.Attivo, ct))
                        return Esiti.Campo(Campo("tipoLavorazioneId"), "Lavorazione non valida");
                    proposta = await PropostaLavorazioneAsync(db, r.TipoLavorazioneId!.Value, ct);
                    if (proposta is null)
                        return Esiti.Campo(Campo("tipoLavorazioneId"), "Lavorazione non valida");
                }

                riga.Tipo = r.Tipo;
                riga.Ordine = (short)j;
                riga.ArticoloId = r.Tipo == TipoRiga.Articolo ? r.ArticoloId : null;
                riga.TipoLavorazioneId = r.Tipo == TipoRiga.Manodopera ? r.TipoLavorazioneId : null;
                if (nuova) riga.DistintaBaseId = proposta?.DistintaBaseId;
                riga.MostraComponenti = riga.DistintaBaseId is not null && r.MostraComponenti;
                riga.Descrizione = Pulito(r.Descrizione) ?? proposta?.Descrizione ?? riga.Descrizione;

                if (r.Tipo == TipoRiga.Nota)
                {
                    riga.UnitaMisura = null;
                    riga.Quantita = riga.PrezzoUnitario = riga.ScontoPercento = riga.PercentualeIva = 0;
                    riga.CostoUnitario = null;
                    riga.AliquotaIvaId = null;
                    riga.NaturaIva = null;
                }
                else
                {
                    riga.UnitaMisura = Pulito(r.UnitaMisura) ?? (nuova ? proposta?.UnitaMisura : riga.UnitaMisura);
                    riga.Quantita = r.Quantita ?? (nuova ? 1 : riga.Quantita);
                    riga.PrezzoUnitario = req.RicalcolaPrezzi && r.Tipo == TipoRiga.Articolo
                        ? prezzi[r.ArticoloId!.Value]
                        : r.PrezzoUnitario ?? (nuova ? proposta?.PrezzoUnitario ?? 0 : riga.PrezzoUnitario);
                    // Su una riga esistente un costo vuoto significa "sconosciuto".
                    riga.CostoUnitario = r.CostoUnitario ?? (nuova ? proposta?.CostoUnitario : null);
                    riga.ScontoPercento = r.ScontoPercento;

                    var aliquotaId = r.AliquotaIvaId
                        ?? (nuova ? proposta?.AliquotaIvaId ?? predefinita?.Id : riga.AliquotaIvaId);
                    if (aliquotaId is not { } aid || !aliquote.TryGetValue(aid, out var aliquota)
                        || !aliquota.Attivo && !aliquoteUsate.Contains(aid) && proposta?.AliquotaIvaId != aid)
                        return Esiti.Campo(Campo("aliquotaIvaId"), "Aliquota non valida");
                    // Percentuale e natura restano quelle copiate finché non si cambia aliquota.
                    if (nuova || riga.AliquotaIvaId != aid)
                    {
                        riga.AliquotaIvaId = aid;
                        riga.PercentualeIva = aliquota.Percentuale;
                        riga.NaturaIva = aliquota.Natura;
                    }
                }
                righe.Add(riga);
            }
            sezione.Righe.Clear();
            sezione.Righe.AddRange(righe);
            sezioni.Add(sezione);
        }

        var (condizione, erroreCondizione) = await PagamentoProposto.CondizioneAsync(db, req.CondizionePagamentoId,
            x.CondizionePagamentoId, "condizionePagamentoId", ct);
        if (erroreCondizione is not null) return erroreCondizione;
        var (modalita, erroreModalita) = await PagamentoProposto.ModalitaAsync(db, req.ModalitaPagamentoId,
            x.ModalitaPagamentoId, "modalitaPagamentoId", ct);
        if (erroreModalita is not null) return erroreModalita;
        // Alla creazione ciò che manca si propone; in modifica resta quello che c'è.
        if (x.Id == 0)
        {
            var proposta = await PagamentoProposto.VenditaAsync(db, req.SoggettoId,
                commessa?.PreventivoId, ct);
            condizione ??= proposta.Condizione;
            modalita ??= proposta.Modalita;
        }
        if (condizione is not null) PagamentoProposto.Imposta(x, condizione);
        if (modalita is not null) PagamentoProposto.Imposta(x, modalita);

        x.SoggettoId = req.SoggettoId;
        x.ListinoId = req.ListinoId;
        x.VeicoloId = req.VeicoloId;
        x.Oggetto = req.Oggetto.Trim();
        x.Rapido = req.Rapido;
        x.ScontoPercento = req.ScontoPercento;
        x.CondizioniPagamento = Pulito(req.CondizioniPagamento);
        x.Note = Pulito(req.Note);
        x.NoteInterne = Pulito(req.NoteInterne);
        x.Sezioni.Clear();
        x.Sezioni.AddRange(sezioni);
        return Ricalcola(x);
    }

    private static TotaliPreventivo Totali(IEnumerable<SezionePreventivo> sezioni, decimal sconto)
        => CalcolatorePreventivo.Calcola(
            [
                .. sezioni.Select(s => new SezioneDaCalcolare(s.Facoltativa, s.Selezionata,
                [
                    .. s.Righe.Select(r => new RigaDaCalcolare(r.Quantita, r.PrezzoUnitario, r.ScontoPercento,
                        r.PercentualeIva, r.NaturaIva, r.CostoUnitario, r.Tipo == TipoRiga.Nota)),
                ])),
            ], sconto);

    /// <summary>Scrive importi e totali; 400 se non stanno nelle colonne.</summary>
    private static IResult? Ricalcola(Preventivo x)
    {
        TotaliPreventivo t;
        try
        {
            t = Totali(x.Sezioni, x.ScontoPercento);
        }
        catch (OverflowException)
        {
            return Esiti.Campo("sezioni", "Importi troppo grandi");
        }
        if (t.Totale > ImportoMassimo || t.CostoTotale > ImportoMassimo
            || t.Importi.Any(s => s.Any(i => i > ImportoMassimo)))
            return Esiti.Campo("sezioni", "Importi troppo grandi");
        for (var i = 0; i < x.Sezioni.Count; i++)
            for (var j = 0; j < x.Sezioni[i].Righe.Count; j++)
                x.Sezioni[i].Righe[j].Importo = t.Importi[i][j];
        x.Imponibile = t.Imponibile;
        x.Iva = t.Iva;
        x.Totale = t.Totale;
        x.CostoTotale = t.CostoTotale;
        x.CostoParziale = t.CostoParziale;
        return null;
    }

    // --- Scheda ---

    private static async Task<PreventivoDto?> SchedaAsync(AllestimentiDbContext db, int id, int aziendaId,
        TimeProvider clock, CancellationToken ct)
    {
        var letto = await db.Preventivi.AsNoTracking().Where(p => p.Id == id)
            .Select(p => new { p, Xmin = EF.Property<uint>(p, AllestimentiDbContext.Xmin) })
            .FirstOrDefaultAsync(ct);
        if (letto is null) return null;
        // La proiezione non porta con sé le sezioni: si leggono a parte.
        var x = letto.p;
        var sezioni = await db.Preventivi.AsNoTracking().Where(p => p.Id == id).SelectMany(p => p.Sezioni)
            .Include(s => s.Righe).ToListAsync(ct);
        Ordina(sezioni);
        var totali = Totali(sezioni, x.ScontoPercento);

        var soggetto = await db.Soggetti.Where(s => s.Id == x.SoggettoId)
            .Select(s => new { s.NomeCompleto, s.Email }).FirstAsync(ct);
        var veicolo = await db.Veicoli.Where(v => v.Id == x.VeicoloId)
            .Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio)).FirstOrDefaultAsync(ct);
        var idArticoli = sezioni.SelectMany(s => s.Righe).Select(r => r.ArticoloId).OfType<int>().Distinct().ToList();
        var codici = await db.Articoli.Where(a => idArticoli.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Codice, ct);
        var commessa = x.CommessaId is { } cid
            ? await db.Commesse.Where(c => c.Id == cid).Select(c => new { c.Numero, c.Anno }).FirstOrDefaultAsync(ct)
            : null;
        var revisioni = await db.Preventivi.Where(p => p.Anno == x.Anno && p.Numero == x.Numero)
            .OrderBy(p => p.Revisione).Select(p => new RevisioneDto(p.Id, p.Revisione, p.Stato)).ToListAsync(ct);
        var oggi = await db.OggiAsync(aziendaId, clock, ct);

        return new PreventivoDto(x.Id, x.Anno, x.Numero, x.Revisione, x.Stato,
            x.Stato == StatoPreventivo.Inviato && x.ValidoFino < oggi, x.Rapido, x.SoggettoId, soggetto.NomeCompleto,
            soggetto.Email, x.VeicoloId, veicolo, x.Oggetto, x.Data, x.ValidoFino, x.ScontoPercento,
            x.CondizioniPagamento, x.Note, x.NoteInterne, x.Imponibile, x.Iva, x.Totale, x.CostoTotale,
            x.Imponibile - x.CostoTotale, x.CostoParziale, [.. totali.Riepilogo], x.InviatoIl, x.DecisoIl,
            x.MotivoRifiuto, letto.Xmin,
            [
                .. sezioni.Select((s, i) => new SezionePreventivoDto(s.Id, s.Titolo, s.Facoltativa, s.Selezionata,
                    totali.ImportiSezioni[i],
                    [
                        .. s.Righe.Select(r => new RigaPreventivoDto(r.Id, r.Tipo, r.ArticoloId, r.DistintaBaseId,
                            r.TipoLavorazioneId, r.ArticoloId is { } a ? codici[a] : null, r.Descrizione, r.UnitaMisura,
                            r.Quantita, r.PrezzoUnitario, r.CostoUnitario, r.ScontoPercento, r.AliquotaIvaId,
                            r.PercentualeIva, r.NaturaIva, r.MostraComponenti, r.Importo)),
                    ])),
            ],
            revisioni, x.CommessaId, commessa is null ? null : $"{commessa.Numero}/{commessa.Anno}",
            x.ListinoId, await db.NomeListinoAsync(x.ListinoId, ct), await InviiAsync(db, id, ct),
            x.CondizionePagamentoId, x.CondizioneDescrizione, x.ModalitaPagamentoId, x.ModalitaNome);
    }

    private static void Ordina(List<SezionePreventivo> sezioni)
    {
        sezioni.Sort((a, b) => a.Ordine.CompareTo(b.Ordine));
        foreach (var s in sezioni) s.Righe.Sort((a, b) => a.Ordine.CompareTo(b.Ordine));
    }
}
