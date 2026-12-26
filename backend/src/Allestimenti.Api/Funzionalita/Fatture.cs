using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione/fatture: elenco, scheda, bozze libere. Emissione, note di credito e stati nei file collegati.</summary>
public static partial class FattureEndpoints
{
    internal const string Cambiata = "La fattura è cambiata nel frattempo: ricaricala";
    internal const string SolaLettura = "Una fattura emessa non si modifica: per correggerla serve una nota di credito";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapFatture(this RouteGroupBuilder g)
    {
        g.MapGet("/", ElencoAsync);
        g.MapGet("/da-caricare", DaCaricareAsync);
        g.MapGet("/esporta", EsportaAsync);
        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/", CreaLiberaAsync).Valida<FatturaRequest>();
        g.MapPut("/{id:int}", SalvaAsync).Valida<FatturaRequest>();
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.Fatture.FirstOrDefaultAsync(f => f.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Stato != StatoFattura.Bozza || x.Numero is not null) return Esiti.Conflitto("Si elimina solo una bozza senza numero");
            db.Fatture.Remove(x);
            return await db.SalvaOConflittoAsync(Cambiata, ct) ?? Results.NoContent();
        });
        MapAzioniFatture(g);
    }

    // --- Elenco ---

    private static readonly Ordinamenti<Fattura> Ordinamenti = new Ordinamenti<Fattura>(x => x.Id)
        .Campo("data", x => x.Data)
        .Campo("numero", x => x.Anno * 1_000_000L + (x.Numero ?? 0))
        .Campo("totale", x => x.Totale);

    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] string? stato,
        [FromQuery] string? tipo, [FromQuery] short? anno, [FromQuery] int? soggettoId, [FromQuery] int? commessaId,
        AllestimentiDbContext db, CancellationToken ct)
    {
        var q = db.Fatture.AsNoTracking();
        if (stato is not null)
        {
            if (!Enum.TryParse<StatoFattura>(stato, out var s) || !Enum.IsDefined(s)) return Esiti.Campo("stato", "Stato non riconosciuto");
            q = q.Where(x => x.Stato == s);
        }
        if (tipo is not null)
        {
            if (!Enum.TryParse<TipoFattura>(tipo, out var t) || !Enum.IsDefined(t)) return Esiti.Campo("tipo", "Tipo non riconosciuto");
            q = q.Where(x => x.Tipo == t);
        }
        if (anno is { } a) q = q.Where(x => x.Anno == a);
        if (soggettoId is { } cliente) q = q.Where(x => x.SoggettoId == cliente);
        if (commessaId is { } commessa) q = q.Where(x => x.CommessaId == commessa);
        q = q.CercaOAnche(p.Q,
            modello => x => db.Soggetti.Any(s => s.Id == x.SoggettoId && EF.Functions.ILike(
                AllestimentiDbContext.SenzaAccenti(s.NomeCompleto), AllestimentiDbContext.SenzaAccenti(modello), @"\")),
            x => x.NumeroStampato, x => x.Causale);

        if (Ordinamenti.Applica(q, p.Ordina ?? "-data") is not { } ordinata) return Esiti.Campo("ordina", "Ordinamento non ammesso");
        // Le note di credito si sottraggono nei totali.
        var totali = await q.GroupBy(_ => 1).Select(g => new TotaliElencoDto(
            g.Sum(x => x.Tipo == TipoFattura.NotaCredito ? -x.Imponibile : x.Imponibile),
            g.Sum(x => x.Tipo == TipoFattura.NotaCredito ? -x.Iva : x.Iva),
            g.Sum(x => x.Tipo == TipoFattura.NotaCredito ? -x.Totale : x.Totale))).FirstOrDefaultAsync(ct)
            ?? new TotaliElencoDto(0, 0, 0);
        var dimensione = Math.Clamp(p.Dimensione ?? ParametriElenco.DimensionePredefinita, 1, ParametriElenco.DimensioneMassima);
        var salta = (Math.Max(p.Pagina ?? 1, 1) - 1) * dimensione;
        var totale = await q.CountAsync(ct);
        var elementi = await ordinata.Skip(salta).Take(dimensione).Select(x => new FatturaElencoDto(x.Id, x.Tipo, x.Stato,
            x.Anno, x.Numero, x.NumeroStampato, x.Data, x.SoggettoId,
            db.Soggetti.Where(s => s.Id == x.SoggettoId).Select(s => s.NomeCompleto).First(), x.CommessaId, x.Imponibile,
            x.Iva, x.Totale)).ToListAsync(ct);
        return Results.Ok(new FattureElencoRisposta(elementi, totale, totali));
    }

    // --- Scheda ---

    internal static async Task<FatturaDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        var letto = await db.Fatture.AsNoTracking().Include(f => f.Righe).AsSplitQuery()
            .Where(f => f.Id == id).Select(f => new { f, Xmin = EF.Property<uint>(f, AllestimentiDbContext.Xmin) })
            .FirstOrDefaultAsync(ct);
        if (letto is null) return null;
        var f = letto.f;
        var soggetto = await db.Soggetti.AsNoTracking().FirstAsync(s => s.Id == f.SoggettoId, ct);
        var cliente = f.DatiCliente is { } json ? JsonSerializer.Deserialize<CessionarioFatturaPa>(json, Json)! : CessionarioDa(soggetto);
        var commessa = f.CommessaId is { } cid
            ? await db.Commesse.AsNoTracking().Where(c => c.Id == cid).Select(c => c.Numero + "/" + c.Anno + " " + c.Titolo).FirstOrDefaultAsync(ct)
            : null;
        var scadenze = await db.Scadenze.AsNoTracking().Where(s => s.FatturaId == id).OrderBy(s => s.Data).ThenBy(s => s.Id)
            .Select(s => new ScadenzaDto(s.Id, s.Data, s.Importo,
                db.Pagamenti.Where(p => p.ScadenzaId == s.Id).Sum(p => p.Importo))).ToListAsync(ct);
        var note = await db.Fatture.AsNoTracking().Where(n => n.FatturaOrigineId == id).OrderBy(n => n.Data)
            .Select(n => new FatturaCollegataDto(n.Id, n.NumeroStampato, n.Data, n.Tipo, n.Totale)).ToListAsync(ct);
        FatturaCollegataDto? origine = f.FatturaOrigineId is { } oid
            ? await db.Fatture.AsNoTracking().Where(o => o.Id == oid)
                .Select(o => new FatturaCollegataDto(o.Id, o.NumeroStampato, o.Data, o.Tipo, o.Totale)).FirstOrDefaultAsync(ct)
            : null;
        var accontiIds = f.Righe.Select(r => r.FatturaAccontoId).OfType<int>().Distinct().ToList();
        var acconti = accontiIds.Count == 0 ? [] : await db.Fatture.AsNoTracking().Where(a => accontiIds.Contains(a.Id))
            .OrderBy(a => a.Data).Select(a => new FatturaCollegataDto(a.Id, a.NumeroStampato, a.Data, a.Tipo, a.Totale)).ToListAsync(ct);

        var righe = f.Righe.OrderBy(r => r.Ordine).ToList();
        var daTotalizzare = righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva)
            .Select(r => new RigaDaTotalizzare(r.PercentualeIva, r.NaturaIva, r.Importo)).ToList();
        var righeModificabili = await RigheModificabiliAsync(db, f, ct);
        var riepilogo = CalcolatoreFattura.Totali(daTotalizzare).PerAliquota
            .Select(r => new RiepilogoIvaDto(r.Percentuale, r.Natura, r.Imponibile, r.Iva)).ToList();
        return new FatturaDto(f.Id, f.Tipo, f.Stato, f.Anno, f.Numero, f.NumeroStampato, f.Data, f.SoggettoId,
            soggetto.NomeCompleto, ClienteDto(cliente), f.CommessaId, commessa, f.FatturaOrigineId, f.Causale, f.Note,
            f.ModalitaPagamento, f.BolloVirtuale, BolloFattura.Suggerito(daTotalizzare), f.Imponibile, f.Iva, f.Totale,
            riepilogo, f.NomeFile, f.EmessaIl, f.CaricataIl, f.MotivoScarto, f.Stato == StatoFattura.Bozza,
            righeModificabili,
            [.. righe.Select(r => new RigaFatturaDto(r.Id, r.Tipo, r.Descrizione, r.UnitaMisura, r.Quantita, r.PrezzoUnitario,
                r.ScontoPercento, r.AliquotaIvaId, r.PercentualeIva, r.NaturaIva, r.RiferimentoNormativo, r.Importo,
                r.FatturaAccontoId, r.ArticoloId))],
            scadenze, note, origine, acconti, letto.Xmin, f.ListinoId, await db.NomeListinoAsync(f.ListinoId, ct),
            righeModificabili, f.CondizionePagamentoId, f.CondizioneDescrizione, f.ModalitaPagamentoId, f.ModalitaNome,
            f.Stato == StatoFattura.Bozza ? await ScadenzeProposteAsync(db, f, ct) : []);
    }

    /// <summary>Le scadenze che nascerebbero emettendo ora: calcolate a ogni lettura, mai salvate. Le note di credito non ne hanno.</summary>
    internal static async Task<List<ScadenzaCalcolata>> ScadenzeProposteAsync(AllestimentiDbContext db, Fattura f, CancellationToken ct)
    {
        if (f.Tipo == TipoFattura.NotaCredito || f.Totale <= 0) return [];
        var condizione = await db.CondizioniPagamento.AsNoTracking().Include(c => c.Rate)
            .FirstOrDefaultAsync(c => c.Id == f.CondizionePagamentoId, ct);
        return condizione is null
            ? [new ScadenzaCalcolata(f.Data, f.Totale)]
            : CalcolatoreScadenze.Calcola(f.Data, f.Totale, condizione.RateOrdinate());
    }

    /// <summary>Bozza libera, o a consuntivo: di una commessa senza preventivo, le cui righe non derivano da nulla.</summary>
    internal static async Task<bool> RigheModificabiliAsync(AllestimentiDbContext db, Fattura f, CancellationToken ct)
        => f.Stato == StatoFattura.Bozza && f.FatturaOrigineId is null && f.Numero is null
            && (f.CommessaId is null || await db.Commesse.AnyAsync(c => c.Id == f.CommessaId && c.PreventivoId == null, ct));

    private static CessionarioDto ClienteDto(CessionarioFatturaPa c) => new(c.Forma, c.Denominazione, c.Nome, c.Cognome,
        c.IdPaese, c.PartitaIva, c.CodiceFiscale, c.CodiceSdi, c.Pec, c.Via, c.Cap, c.Comune, c.Provincia);

    internal static CessionarioFatturaPa CessionarioDa(Soggetto s) => new(s.Forma, Pulito(s.Denominazione), Pulito(s.Nome),
        Pulito(s.Cognome), s.IdPaese, Pulito(s.PartitaIva), Pulito(s.CodiceFiscale), Pulito(s.CodiceSdi), Pulito(s.Pec),
        Pulito(s.Via), Pulito(s.Cap), Pulito(s.Comune), Pulito(s.Provincia));

    internal static CedenteFatturaPa CedenteDa(Azienda a) => new(a.RagioneSociale, Pulito(a.PartitaIva), Pulito(a.CodiceFiscale) ?? Pulito(a.PartitaIva),
        a.RegimeFiscale, Pulito(a.SedeVia), Pulito(a.SedeCap), Pulito(a.SedeComune), Pulito(a.SedeProvincia), Pulito(a.ReaUfficio),
        Pulito(a.ReaNumero), a.CapitaleSociale, a.SocioUnico, a.InLiquidazione, Pulito(a.Telefono), Pulito(a.Email));

    internal static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static void Ricalcola(Fattura f)
    {
        var t = CalcolatoreFattura.Totali(f.Righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva)
            .Select(r => new RigaDaTotalizzare(r.PercentualeIva, r.NaturaIva, r.Importo)));
        f.Imponibile = t.Imponibile;
        f.Iva = t.Iva;
        f.Totale = t.Totale;
    }

    // --- Bozze libere ---

    private static async Task<IResult> CreaLiberaAsync(FatturaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (req.SoggettoId is not { } sid || !await db.Soggetti.AnyAsync(s => s.Id == sid && s.StatoCliente != null && s.Attivo, ct))
            return Esiti.Campo("soggettoId", "Cliente non valido");
        if (req.Righe is null or { Count: 0 }) return Esiti.Campo("righe", "Aggiungi almeno una riga");
        if (await db.VerificaListinoAsync(req.ListinoId, null, ct) is { } nonValido) return nonValido;
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var f = new Fattura
        {
            Tipo = TipoFattura.Fattura, SoggettoId = sid, Data = req.Data ?? oggi, Causale = Pulito(req.Causale), Note = Pulito(req.Note),
            BolloVirtuale = req.BolloVirtuale, ListinoId = req.ListinoId,
        };
        var proposta = await PagamentoProposto.VenditaAsync(db, sid, null, ct);
        PagamentoProposto.Imposta(f, proposta.Condizione);
        PagamentoProposto.Imposta(f, proposta.Modalita);
        if (await ApplicaPagamentoAsync(f, req, db, ct) is { } scelta) return scelta;
        f.Anno = (short)f.Data.Year;
        if (await ApplicaRigheAsync(f, req.Righe, db, ct, req.RicalcolaPrezzi) is { } errore) return errore;
        Ricalcola(f);
        f.Firma(ctx, true);
        db.Fatture.Add(f);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Created($"{f.Id}", await SchedaAsync(db, f.Id, ct));
    }

    private static async Task<IResult> SalvaAsync(int id, FatturaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        CancellationToken ct)
    {
        if (await db.Fatture.Include(f => f.Righe).FirstOrDefaultAsync(f => f.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoFattura.Bozza) return Esiti.Conflitto(SolaLettura);
        var voce = db.Entry(x);
        if (voce.Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiata);

        // Una scartata corretta mantiene numero e data.
        if (req.Data is { } data && x.Numero is null) { x.Data = data; x.Anno = (short)data.Year; }
        x.Causale = Pulito(req.Causale);
        x.Note = Pulito(req.Note);
        if (await ApplicaPagamentoAsync(x, req, db, ct) is { } scelta) return scelta;
        x.BolloVirtuale = req.BolloVirtuale;
        if (await RigheModificabiliAsync(db, x, ct))
        {
            // Il cliente di una fattura a consuntivo è quello della commessa.
            if (x.CommessaId is null && req.SoggettoId is { } sid && sid != x.SoggettoId)
            {
                if (!await db.Soggetti.AnyAsync(s => s.Id == sid && s.StatoCliente != null && s.Attivo, ct))
                    return Esiti.Campo("soggettoId", "Cliente non valido");
                x.SoggettoId = sid;
            }
            if (req.ListinoId != x.ListinoId)
            {
                if (await db.VerificaListinoAsync(req.ListinoId, x.ListinoId, ct) is { } nonValido) return nonValido;
                x.ListinoId = req.ListinoId;
            }
            if (req.Righe is { } righe)
            {
                if (righe.Count == 0) return Esiti.Campo("righe", "Aggiungi almeno una riga");
                if (await ApplicaRigheAsync(x, righe, db, ct, req.RicalcolaPrezzi) is { } errore) return errore;
            }
        }
        else if (req.ListinoId != x.ListinoId)
            return Esiti.Campo("listinoId", "Il listino di questa fattura è quello della commessa o della fattura d'origine");
        else if (req.Righe is not null)
            return Esiti.Campo("righe", "Le righe di questa fattura derivano dalla commessa o dalla fattura d'origine");
        Ricalcola(x);
        if (x.Totale < 0) return Esiti.Conflitto("Il totale non può essere negativo");
        x.Firma(ctx, false);
        // La testata si riscrive anche se cambiano solo le righe: così xmin avanza sempre.
        voce.Property(p => p.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    /// <summary>Condizione e modalità scelte nella richiesta; ciò che non è indicato resta com'è.</summary>
    private static async Task<IResult?> ApplicaPagamentoAsync(Fattura f, FatturaRequest req, AllestimentiDbContext db,
        CancellationToken ct)
    {
        // Una nota di credito non ha rate.
        if (f.Tipo != TipoFattura.NotaCredito)
        {
            var (condizione, errore) = await PagamentoProposto.CondizioneAsync(db, req.CondizionePagamentoId,
                f.CondizionePagamentoId, "condizionePagamentoId", ct);
            if (errore is not null) return errore;
            if (condizione is not null) PagamentoProposto.Imposta(f, condizione);
        }
        var (modalita, erroreModalita) = await PagamentoProposto.ModalitaAsync(db, req.ModalitaPagamentoId,
            f.ModalitaPagamentoId, "modalitaPagamentoId", ct);
        if (erroreModalita is not null) return erroreModalita;
        if (modalita is not null) PagamentoProposto.Imposta(f, modalita);
        return null;
    }

    /// <summary>Sostituisce le righe con quelle richieste, calcolando importi e copiando le aliquote. Null se va bene.</summary>
    /// <param name="ricalcolaPrezzi">Le righe da articolo prendono il prezzo del listino della fattura.</param>
    /// <param name="ammessi">Articoli accettati anche se disattivati: quelli già sul documento.</param>
    internal static async Task<IResult?> ApplicaRigheAsync(Fattura f, List<RigaFatturaRequest> richieste, AllestimentiDbContext db,
        CancellationToken ct, bool ricalcolaPrezzi = false, IEnumerable<int?>? ammessi = null)
    {
        var aliquote = await db.AliquoteIva.AsNoTracking().Where(a => a.Attivo).ToDictionaryAsync(a => a.Id, ct);
        var predefinita = aliquote.Values.FirstOrDefault(a => a.Predefinita);
        var unita = await db.UnitaMisura.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Sigla, ct);
        var articoliIds = richieste.Select(r => r.ArticoloId).OfType<int>().Distinct().ToList();
        var giaUsati = (ammessi ?? f.Righe.Select(r => r.ArticoloId)).OfType<int>().ToList();
        var articoli = await db.Articoli.AsNoTracking()
            .Where(a => articoliIds.Contains(a.Id) && (a.Attivo || giaUsati.Contains(a.Id))).ToDictionaryAsync(a => a.Id, ct);
        var prezzi = await PrezziVendita.CaricaAsync(db, f.ListinoId, articoliIds, ct);
        var lavorazioniIds = richieste.Select(r => r.TipoLavorazioneId).OfType<int>().Distinct().ToList();
        var lavorazioni = await db.TipiLavorazione.AsNoTracking().Where(t => lavorazioniIds.Contains(t.Id) && t.Attivo)
            .ToDictionaryAsync(t => t.Id, ct);

        var nuove = new List<RigaFattura>();
        for (var i = 0; i < richieste.Count; i++)
        {
            var r = richieste[i];
            string Campo(string nome) => $"righe[{i}].{nome}";
            var riga = new RigaFattura { Ordine = (short)i, Tipo = r.Tipo };
            AliquotaIva? aliquota = null;
            string? descrizione = Pulito(r.Descrizione), um = Pulito(r.UnitaMisura);
            decimal? prezzo = r.PrezzoUnitario;
            int? aliquotaId = r.AliquotaIvaId;
            if (r.Tipo == TipoRigaFattura.Normale)
            {
                if (r.ArticoloId is { } aid)
                {
                    if (!articoli.TryGetValue(aid, out var art)) return Esiti.Campo(Campo("articoloId"), "Articolo non valido");
                    descrizione ??= art.Descrizione;
                    um ??= unita.GetValueOrDefault(art.UnitaMisuraId);
                    prezzo = ricalcolaPrezzi ? prezzi[aid] : prezzo ?? prezzi[aid];
                    riga.ArticoloId = aid;
                    aliquotaId ??= art.AliquotaIvaId;
                }
                else if (r.TipoLavorazioneId is { } tid)
                {
                    if (!lavorazioni.TryGetValue(tid, out var lav)) return Esiti.Campo(Campo("tipoLavorazioneId"), "Lavorazione non valida");
                    descrizione ??= lav.Nome;
                    um ??= "h";
                    prezzo ??= lav.TariffaOraria;
                    aliquotaId ??= lav.AliquotaIvaId;
                }
                if (descrizione is null) return Esiti.Campo(Campo("descrizione"), "Indica la descrizione");
                if (r.Quantita is not { } quantita) return Esiti.Campo(Campo("quantita"), "Indica la quantità");
                if (prezzo is not { } p) return Esiti.Campo(Campo("prezzoUnitario"), "Indica il prezzo");
                aliquota = aliquotaId is { } id ? aliquote.GetValueOrDefault(id) : predefinita;
                if (aliquota is null) return Esiti.Campo(Campo("aliquotaIvaId"), "Aliquota non valida");
                riga.Quantita = quantita;
                riga.PrezzoUnitario = p;
                riga.ScontoPercento = r.ScontoPercento;
                riga.Importo = CalcolatorePreventivo.ImportoRiga(quantita, p, r.ScontoPercento);
                riga.AliquotaIvaId = aliquota.Id;
                riga.PercentualeIva = aliquota.Percentuale;
                riga.NaturaIva = aliquota.Natura;
                riga.RiferimentoNormativo = aliquota.RiferimentoNormativo;
            }
            else if (descrizione is null) return Esiti.Campo(Campo("descrizione"), "Indica il testo");
            riga.Descrizione = descrizione;
            riga.UnitaMisura = um;
            nuove.Add(riga);
        }
        // Una riga descrittiva porta l'aliquota della prima riga con importo, per non creare aliquote senza riepilogo.
        var prima = nuove.FirstOrDefault(n => n.Tipo == TipoRigaFattura.Normale);
        foreach (var d in nuove.Where(n => n.Tipo == TipoRigaFattura.Descrittiva))
        {
            d.PercentualeIva = prima?.PercentualeIva ?? predefinita?.Percentuale ?? 0;
            d.NaturaIva = prima is not null ? prima.NaturaIva : predefinita?.Natura;
            d.AliquotaIvaId = prima?.AliquotaIvaId;
        }
        if (prima is null) return Esiti.Campo("righe", "Aggiungi almeno una riga con importo");

        db.RigheFattura.RemoveRange(f.Righe.ToList());
        f.Righe.Clear();
        foreach (var n in nuove) f.Righe.Add(n);
        return null;
    }
}
