using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione/commesse: apertura, elenco, scheda e dati generali.</summary>
public static partial class CommesseEndpoints
{
    internal const string Cambiata = "La commessa è cambiata nel frattempo: ricaricala";

    private static readonly Ordinamenti<Commessa> Ordinamenti = new Ordinamenti<Commessa>(x => x.Id)
        .Campo("numero", x => x.Anno * 1_000_000L + x.Numero)
        .Campo("consegnaPrevista", x => x.ConsegnaPrevista)
        .Campo("stato", x => x.Stato);

    public static void MapCommesse(this RouteGroupBuilder g)
    {
        g.MapGet("/", ElencoAsync);
        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/", ApriAsync).Valida<ApriCommessaRequest>();
        g.MapPut("/{id:int}", SalvaAsync).Valida<CommessaRequest>();
        MapAzioni(g);
    }

    /// <summary>/gestione/soggetti/{id}/commesse e /gestione/veicoli/{id}/commesse.</summary>
    public static void MapCommesseSoggetto(this RouteGroupBuilder g)
        => g.MapGet("/{id:int}/commesse", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Soggetti.AnyAsync(s => s.Id == id, ct)
                ? Results.Ok(await ElencoCompletoAsync(db, db.Commesse.Where(c => c.SoggettoId == id), ct))
                : Results.NotFound());

    public static void MapCommesseVeicolo(this RouteGroupBuilder g)
        => g.MapGet("/{id:int}/commesse", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Veicoli.AnyAsync(v => v.Id == id, ct)
                ? Results.Ok(await ElencoCompletoAsync(db, db.Commesse.Where(c => c.VeicoloId == id), ct))
                : Results.NotFound());

    private static async Task<List<CommessaElencoDto>> ElencoCompletoAsync(AllestimentiDbContext db,
        IQueryable<Commessa> q, CancellationToken ct)
        => await q.AsNoTracking().OrderByDescending(c => c.Anno).ThenByDescending(c => c.Numero)
            .Select(c => new CommessaElencoDto(c.Id, c.Anno, c.Numero, c.Tipo, c.Stato, c.Titolo, c.SoggettoId,
                db.Soggetti.Where(s => s.Id == c.SoggettoId).Select(s => s.NomeCompleto).First(),
                db.Veicoli.Where(v => v.Id == c.VeicoloId).Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio))
                    .FirstOrDefault(),
                c.ArrivoPrevisto, c.ConsegnaPrevista, c.RicavoPrevisto))
            .ToListAsync(ct);

    /// <param name="stato">Uno stato, oppure "aperte" (da iniziare, in lavorazione, sospese e completate).</param>
    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] string? stato,
        [FromQuery] string? tipo, [FromQuery] int? soggettoId, [FromQuery] int? veicoloId, AllestimentiDbContext db,
        CancellationToken ct)
    {
        var q = db.Commesse.AsNoTracking();
        if (stato == "aperte") q = q.Where(x => x.Stato != StatoCommessa.Consegnata && x.Stato != StatoCommessa.Annullata);
        else if (stato is not null)
        {
            if (!Enum.TryParse<StatoCommessa>(stato, out var s) || !Enum.IsDefined(s))
                return Esiti.Campo("stato", "Stato non riconosciuto");
            q = q.Where(x => x.Stato == s);
        }
        if (tipo is not null)
        {
            if (!Enum.TryParse<TipoCommessa>(tipo, out var t) || !Enum.IsDefined(t))
                return Esiti.Campo("tipo", "Tipo non riconosciuto");
            q = q.Where(x => x.Tipo == t);
        }
        if (soggettoId is { } cliente) q = q.Where(x => x.SoggettoId == cliente);
        if (veicoloId is { } veicolo) q = q.Where(x => x.VeicoloId == veicolo);

        // Il testo cerca nel titolo, nel cliente e nella targa; un numero anche nel numero della commessa.
        var numero = int.TryParse(p.Q?.Trim(), out var n) ? n : (int?)null;
        q = q.CercaOAnche(p.Q,
            modello => x => x.Numero == numero
                || db.Soggetti.Any(s => s.Id == x.SoggettoId && EF.Functions.ILike(
                    AllestimentiDbContext.SenzaAccenti(s.NomeCompleto), AllestimentiDbContext.SenzaAccenti(modello), @"\"))
                || db.Veicoli.Any(v => v.Id == x.VeicoloId
                    && EF.Functions.ILike(v.Targa ?? "", modello.Replace(" ", ""), @"\")),
            x => x.Titolo);

        return await q.PaginaAsync(p with { Ordina = p.Ordina ?? "-numero" }, Ordinamenti, x => new CommessaElencoDto(
            x.Id, x.Anno, x.Numero, x.Tipo, x.Stato, x.Titolo, x.SoggettoId,
            db.Soggetti.Where(s => s.Id == x.SoggettoId).Select(s => s.NomeCompleto).First(),
            db.Veicoli.Where(v => v.Id == x.VeicoloId).Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio))
                .FirstOrDefault(),
            x.ArrivoPrevisto, x.ConsegnaPrevista, x.RicavoPrevisto), ct);
    }

    // --- Apertura ---

    private static async Task<IResult> ApriAsync(ApriCommessaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        Preventivo? preventivo = null;
        if (req.PreventivoId is { } pid)
        {
            preventivo = await db.Preventivi.Include(p => p.Sezioni).ThenInclude(s => s.Righe).AsSplitQuery()
                .FirstOrDefaultAsync(p => p.Id == pid, ct);
            if (preventivo is null) return Esiti.Campo("preventivoId", "Preventivo non valido");
            if (preventivo.CommessaId is not null)
                return Esiti.Conflitto("Una variante non apre una commessa: si accetta dentro la sua commessa");
            if (preventivo.Stato != StatoPreventivo.Accettato)
                return Esiti.Conflitto("Si apre una commessa solo da un preventivo accettato");
            if (await db.Commesse.Where(c => c.PreventivoId == pid && c.Stato != StatoCommessa.Annullata)
                    .Select(c => new { c.Id, c.Numero, c.Anno }).FirstOrDefaultAsync(ct) is { } esistente)
                return Results.Problem(statusCode: 409, type: "commessa-esistente",
                    title: $"Da questo preventivo è già stata aperta la commessa {esistente.Numero}/{esistente.Anno}",
                    extensions: new Dictionary<string, object?> { ["commessaId"] = esistente.Id });
        }

        var soggettoId = preventivo?.SoggettoId ?? req.SoggettoId!.Value;
        if (preventivo is null && !await db.Soggetti.AnyAsync(s => s.Id == soggettoId && s.StatoCliente != null && s.Attivo, ct))
            return Esiti.Campo("soggettoId", "Cliente non valido");
        var veicoloId = preventivo?.VeicoloId ?? req.VeicoloId;
        if (veicoloId is { } vid && preventivo?.VeicoloId is null
            && !await db.Veicoli.AnyAsync(v => v.Id == vid && v.Attivo, ct))
            return Esiti.Campo("veicoloId", "Veicolo non valido");
        if (preventivo is null && await db.VerificaListinoAsync(req.ListinoId, null, ct) is { } nonValido) return nonValido;

        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var x = new Commessa
        {
            Anno = (short)oggi.Year, Tipo = req.Tipo, SoggettoId = soggettoId, VeicoloId = veicoloId,
            ListinoId = preventivo is null ? req.ListinoId : preventivo.ListinoId,
            PreventivoId = preventivo?.Id, Titolo = Pulito(req.Titolo) ?? preventivo!.Oggetto,
            ArrivoPrevisto = req.ArrivoPrevisto, ConsegnaPrevista = req.ConsegnaPrevista,
        };
        if (x.Titolo.Length > 200) x.Titolo = x.Titolo[..200];

        if (preventivo is null)
            x.Fasi.Add(new FaseCommessa { Descrizione = "Manutenzione", Ordine = 0 });
        else
        {
            var esplosione = await EsplosioneAsync(db, preventivo, ct);
            x.CostoPreventivato = preventivo.CostoTotale;
            x.RicavoPrevisto = preventivo.Imponibile;
            AggiungiVoci(x, preventivo.Id, esplosione);
            AggiungiFasi(x, esplosione);
            if (req.Tipo == TipoCommessa.Allestimento) await ProponiAccontiAsync(x, db, ct);
        }
        x.Firma(ctx, true);

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        x.Numero = await db.ProssimoNumeroAsync(azienda.Id, TipoDocumento.Commessa, x.Anno, ct);
        db.Commesse.Add(x);
        if (await db.SalvaOConflittoAsync("Da questo preventivo è già stata aperta una commessa", ct) is { } conflitto)
            return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, x.Id, ct));
    }

    internal static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static void AggiungiVoci(Commessa x, int preventivoId, RisultatoEsplosione e)
    {
        x.Voci.AddRange(e.Voci.Select(v => new VoceBudget
        {
            PreventivoId = preventivoId, Tipo = v.Tipo, ArticoloId = v.ArticoloId, TipoLavorazioneId = v.TipoLavorazioneId,
            Descrizione = v.Descrizione, UnitaMisura = v.UnitaMisura, Quantita = v.Quantita, Minuti = v.Minuti,
            CostoUnitario = v.CostoUnitario, Costo = v.Costo,
        }));
    }

    internal static void AggiungiFasi(Commessa x, RisultatoEsplosione e)
    {
        foreach (var f in e.Fasi)
            x.Fasi.Add(new FaseCommessa
            {
                TipoLavorazioneId = f.TipoLavorazioneId, Descrizione = f.Descrizione, MinutiPrevisti = Math.Max(0, f.Minuti),
                Ordine = (short)x.Fasi.Count,
            });
    }

    /// <summary>Si ripropone il piano in percentuale dell'ultima commessa di Allestimento; la prima volta, nessun acconto.</summary>
    private static async Task ProponiAccontiAsync(Commessa x, AllestimentiDbContext db, CancellationToken ct)
    {
        var rate = await db.Commesse.Where(c => c.Tipo == TipoCommessa.Allestimento && c.Stato != StatoCommessa.Annullata
                && c.Rate.Any(r => r.Percentuale != null))
            .OrderByDescending(c => c.Id).Select(c => c.Rate.Where(r => r.Percentuale != null).OrderBy(r => r.Ordine).ToList())
            .FirstOrDefaultAsync(ct);
        if (rate is null) return;
        foreach (var r in rate)
            x.Rate.Add(new RataCommessa
            {
                Descrizione = r.Descrizione, Percentuale = r.Percentuale, Evento = r.Evento, Ordine = r.Ordine,
                DataPrevista = null,
                Importo = EsplosoreBudget.Arrotonda(x.RicavoPrevisto * r.Percentuale!.Value / 100),
            });
        // Una rata a data fissa senza data non ha senso per una commessa nuova.
        x.Rate.RemoveAll(r => r.Evento == EventoRata.Data && r.DataPrevista is null);
    }

    // --- Esplosione ---

    /// <summary>Le righe che contano di un preventivo diventano voci di budget e fasi.</summary>
    internal static async Task<RisultatoEsplosione> EsplosioneAsync(AllestimentiDbContext db, Preventivo p,
        CancellationToken ct)
    {
        var righe = p.Sezioni.Where(s => !s.Facoltativa || s.Selezionata).OrderBy(s => s.Ordine)
            .SelectMany(s => s.Righe.OrderBy(r => r.Ordine)).ToList();

        var lavorazioni = await db.TipiLavorazione.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        var attive = await db.DistinteBase.AsNoTracking().Where(d => d.Stato == StatoDistinta.Attiva)
            .Include(d => d.Righe).Include(d => d.Fasi).AsSplitQuery().ToListAsync(ct);
        var salvateIds = righe.Select(r => r.DistintaBaseId).OfType<int>().Distinct().ToList();
        var salvate = salvateIds.Count == 0 ? []
            : await db.DistinteBase.AsNoTracking().Where(d => salvateIds.Contains(d.Id))
                .Include(d => d.Righe).Include(d => d.Fasi).AsSplitQuery().ToListAsync(ct);

        DistintaEsplosione Contenuto(DistintaBase d) => new(
            [.. d.Righe.OrderBy(r => r.Ordine).Select(r => new ComponenteDistinta(r.ArticoloId, r.Quantita, r.ScartoPercento))],
            [
                .. d.Fasi.OrderBy(f => f.Ordine).Select(f => new FaseEsplosione(f.TipoLavorazioneId,
                    Pulito(f.Descrizione) ?? lavorazioni[f.TipoLavorazioneId].Nome, f.Minuti,
                    lavorazioni[f.TipoLavorazioneId].CostoOrarioStandard)),
            ]);

        var ids = attive.Concat(salvate).SelectMany(d => d.Righe).Select(r => r.ArticoloId)
            .Concat(righe.Select(r => r.ArticoloId).OfType<int>()).Distinct().ToList();
        var articoli = await db.Articoli.AsNoTracking().Where(a => ids.Contains(a.Id)).ToListAsync(ct);
        var unita = await db.UnitaMisura.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Sigla, ct);
        var sotto = attive.ToDictionary(d => d.ArticoloId);
        var dati = articoli.ToDictionary(a => a.Id, a => new ArticoloEsplosione(a.Id, a.Descrizione,
            unita.GetValueOrDefault(a.UnitaMisuraId, ""), a.Tipo, a.Costo,
            a.Tipo == TipoArticolo.Assieme && sotto.TryGetValue(a.Id, out var d) ? Contenuto(d) : null));

        return EsplosoreBudget.Esplodi(
            righe.Select(r => new RigaDaEsplodere(r.Tipo, r.ArticoloId, r.DistintaBaseId, r.TipoLavorazioneId,
                r.Descrizione, r.UnitaMisura, r.Quantita, r.CostoUnitario)),
            salvate.ToDictionary(d => d.Id, Contenuto), dati);
    }

    // --- Dati generali ---

    private static async Task<IResult> SalvaAsync(int id, CommessaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        var voce = db.Entry(x);
        if (voce.Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiata);
        if (x.Stato == StatoCommessa.Annullata) return Esiti.Conflitto("Una commessa annullata non si modifica");

        if (req.VeicoloId != x.VeicoloId)
        {
            if (x.Stato == StatoCommessa.Consegnata)
                return Esiti.Conflitto("Una commessa consegnata non cambia veicolo");
            if (req.VeicoloId is { } vid && !await db.Veicoli.AnyAsync(v => v.Id == vid && v.Attivo, ct))
                return Esiti.Campo("veicoloId", "Veicolo non valido");
            if (req.VeicoloId is null && x.Stato != StatoCommessa.DaIniziare)
                return Esiti.Campo("veicoloId", "Una commessa avviata ha un veicolo");
        }

        if (req.ListinoId != x.ListinoId)
        {
            if (x.PreventivoId is not null)
                return Esiti.Conflitto("Il listino è quello del preventivo accettato: non si cambia");
            if (await db.Fatture.AnyAsync(f => f.CommessaId == id, ct))
                return Esiti.Conflitto("L'intervento ha già una fattura: il listino non si cambia");
            if (await db.VerificaListinoAsync(req.ListinoId, x.ListinoId, ct) is { } nonValido) return nonValido;
            x.ListinoId = req.ListinoId;
        }

        x.Titolo = req.Titolo.Trim();
        x.VeicoloId = req.VeicoloId;
        x.ArrivoPrevisto = req.ArrivoPrevisto;
        x.ConsegnaPrevista = req.ConsegnaPrevista;
        x.ArrivatoIl = req.ArrivatoIl;
        x.KmArrivo = req.KmArrivo;
        x.NoteInterne = Pulito(req.NoteInterne);
        x.NoteOfficina = Pulito(req.NoteOfficina);

        // I chilometri all'arrivo aggiornano quelli del veicolo, se sono di più.
        if (req.KmArrivo is { } km && req.VeicoloId is { } veicoloId
            && await db.Veicoli.FirstOrDefaultAsync(v => v.Id == veicoloId, ct) is { } veicolo
            && (veicolo.Chilometri is null || veicolo.Chilometri < km))
        {
            veicolo.Chilometri = km;
            veicolo.ChilometriAl = req.ArrivatoIl ?? await db.OggiAsync(azienda.Id, clock, ct);
            veicolo.Firma(ctx, false);
        }

        x.Firma(ctx, false);
        // La testata si riscrive sempre: così xmin avanza anche se cambiano solo le fasi o gli acconti.
        voce.Property(p => p.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    // --- Scheda ---

    internal static async Task<CommessaDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        var letto = await db.Commesse.AsNoTracking().Where(c => c.Id == id)
            .Select(c => new { c, Xmin = EF.Property<uint>(c, AllestimentiDbContext.Xmin) })
            .FirstOrDefaultAsync(ct);
        if (letto is null) return null;
        var x = letto.c;
        var voci = await db.VociBudget.AsNoTracking().Where(v => v.CommessaId == id).OrderBy(v => v.Id).ToListAsync(ct);
        var fasi = await db.FasiCommessa.AsNoTracking().Where(f => f.CommessaId == id).OrderBy(f => f.Ordine).ThenBy(f => f.Id)
            .ToListAsync(ct);
        var rate = await db.RateCommessa.AsNoTracking().Where(r => r.CommessaId == id).OrderBy(r => r.Ordine).ToListAsync(ct);
        var nomi = await NomiDipendentiAsync(db, fasi.Select(f => f.FattaDaId), ct);

        var soggetto = await db.Soggetti.Where(s => s.Id == x.SoggettoId).Select(s => s.NomeCompleto).FirstAsync(ct);
        var veicolo = await db.Veicoli.Where(v => v.Id == x.VeicoloId)
            .Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio)).FirstOrDefaultAsync(ct);
        var preventivo = x.PreventivoId is { } pid
            ? await db.Preventivi.Where(p => p.Id == pid).Select(p => new { p.Numero, p.Anno, p.Revisione }).FirstOrDefaultAsync(ct)
            : null;
        var varianti = await db.Preventivi.AsNoTracking().Where(p => p.CommessaId == id)
            .OrderBy(p => p.Anno).ThenBy(p => p.Numero).ThenBy(p => p.Revisione)
            .Select(p => new VarianteDto(p.Id, p.Anno, p.Numero, p.Revisione, p.Stato, p.Oggetto, p.Imponibile))
            .ToListAsync(ct);

        var listinoModificabile = x.PreventivoId is null && x.Stato != StatoCommessa.Annullata
            && !await db.Fatture.AnyAsync(f => f.CommessaId == id, ct);
        var costoBudget = voci.Sum(v => v.Costo ?? 0);
        var acconti = rate.Sum(r => r.Importo);
        return new CommessaDto(x.Id, x.Anno, x.Numero, x.Tipo, x.Stato, x.SoggettoId, soggetto, x.VeicoloId, veicolo,
            x.PreventivoId, preventivo is null ? null
                : $"{preventivo.Numero}/{preventivo.Anno}" + (preventivo.Revisione == 0 ? "" : $" rev. {preventivo.Revisione}"),
            x.Titolo, x.ArrivoPrevisto, x.ConsegnaPrevista, x.ArrivatoIl, x.ConsegnatoIl, x.KmArrivo, x.NoteInterne,
            x.NoteOfficina, x.MotivoAnnullo, x.CostoPreventivato, x.RicavoPrevisto, costoBudget,
            x.RicavoPrevisto - x.CostoPreventivato, voci.Any(v => v.Costo is null),
            [.. voci.Where(v => v.Costo is null).Select(v => v.Id)], acconti, x.RicavoPrevisto - acconti,
            x.ChiaveConferma is not null, letto.Xmin,
            [.. voci.Select(v => new VoceBudgetDto(v.Id, v.PreventivoId, v.Tipo, v.ArticoloId, v.TipoLavorazioneId,
                v.Descrizione, v.UnitaMisura, v.Quantita, v.Minuti, v.CostoUnitario, v.Costo))],
            [.. fasi.Select(f => new FaseDto(f.Id, f.TipoLavorazioneId, f.Descrizione, f.MinutiPrevisti, f.Stato, f.FattaIl,
                f.FattaDaId is { } d ? nomi.GetValueOrDefault(d) : null, f.NonPrimaDel, f.EntroIl, f.DipendentePreferitoId,
                f.DopoFaseId))],
            [.. rate.Select(r => new AccontoDto(r.Id, r.Descrizione, r.Percentuale, r.Importo, r.Evento, r.DataPrevista))],
            varianti, x.ListinoId, await db.NomeListinoAsync(x.ListinoId, ct), listinoModificabile);
    }

    internal static async Task<Dictionary<int, string>> NomiDipendentiAsync(AllestimentiDbContext db,
        IEnumerable<int?> ids, CancellationToken ct)
    {
        var elenco = ids.OfType<int>().Distinct().ToList();
        if (elenco.Count == 0) return [];
        return await db.Dipendenti.AsNoTracking().Where(d => elenco.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Nome + " " + d.Cognome, ct);
    }
}
