using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Pdf;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Stati, fasi, acconti, varianti e conferma d'ordine.</summary>
public static partial class CommesseEndpoints
{
    private static void MapAzioni(RouteGroupBuilder g)
    {
        g.MapPost("/{id:int}/stato", StatoAsync).Valida<StatoCommessaRequest>();
        g.MapPut("/{id:int}/fasi", FasiAsync).Valida<FasiRequest>();
        g.MapPut("/{id:int}/fasi/{faseId:int}/vincoli", VincoliAsync).Valida<VincoliFaseRequest>();
        g.MapPut("/{id:int}/acconti", AccontiAsync).Valida<AccontiRequest>();
        g.MapPost("/{id:int}/varianti", VarianteAsync);
        g.MapPost("/{id:int}/conferma-ordine", ConfermaAsync);
        g.MapGet("/{id:int}/conferma-ordine", ScaricaConfermaAsync);
    }

    /// <summary>Le transizioni ammesse; la riapertura di una commessa consegnata è solo dell'Amministratore.</summary>
    private static readonly Dictionary<StatoCommessa, StatoCommessa[]> Transizioni = new()
    {
        [StatoCommessa.DaIniziare] = [StatoCommessa.InLavorazione, StatoCommessa.Annullata],
        [StatoCommessa.InLavorazione] = [StatoCommessa.Sospesa, StatoCommessa.Completata, StatoCommessa.Annullata],
        [StatoCommessa.Sospesa] = [StatoCommessa.InLavorazione, StatoCommessa.Annullata],
        [StatoCommessa.Completata] = [StatoCommessa.InLavorazione, StatoCommessa.Consegnata, StatoCommessa.Annullata],
        [StatoCommessa.Consegnata] = [StatoCommessa.InLavorazione],
        [StatoCommessa.Annullata] = [],
    };

    public static bool TransizioneAmmessa(StatoCommessa da, StatoCommessa a) => Transizioni[da].Contains(a);

    private static bool Chiusa(Commessa x) => x.Stato is StatoCommessa.Consegnata or StatoCommessa.Annullata;

    private static async Task<IResult> StatoAsync(int id, StatoCommessaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.Include(c => c.Fasi).FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x)
            return Results.NotFound();
        if (!TransizioneAmmessa(x.Stato, req.Stato))
            return Esiti.Conflitto($"Una commessa {x.Stato} non può passare a {req.Stato}");
        if (x.Stato == StatoCommessa.Consegnata && ctx.Ruolo != RuoloDipendente.Amministratore)
            return Results.Problem(statusCode: 403, title: "Solo l'Amministratore riapre una commessa consegnata");
        if (await db.ConsuntivoChiusoAsync(id, ct)) return Esiti.Conflitto(ConsuntivoEndpoints.Chiuso);
        if (req.Stato == StatoCommessa.InLavorazione && x.VeicoloId is null)
            return Esiti.Campo("veicoloId", "Indica il veicolo prima di iniziare");

        if (req.Stato == StatoCommessa.Completata && !req.ConfermaFasi)
        {
            var aperte = x.Fasi.Where(f => f.Stato != StatoFase.Fatta).OrderBy(f => f.Ordine)
                .Select(f => new { f.Id, f.Descrizione }).ToList();
            if (aperte.Count > 0)
                return Results.Problem(statusCode: 409, type: "fasi-aperte",
                    title: $"Ci sono {aperte.Count} fasi non fatte: conferma per completare comunque",
                    extensions: new Dictionary<string, object?> { ["fasi"] = aperte });
        }

        if (req.Stato == StatoCommessa.Consegnata && !req.ConfermaDocumenti)
        {
            // La consegna può precedere la pratica: si chiede conferma, non si blocca.
            var mancanti = await db.Fascicoli.Where(f => f.CommessaId == id).SelectMany(f => f.Voci)
                .Where(v => v.Obbligatoria && (v.Stato == StatoVoce.DaFare || v.Stato == StatoVoce.Richiesta))
                .OrderBy(v => v.Ordine).Select(v => new { v.Id, v.Titolo }).ToListAsync(ct);
            if (mancanti.Count > 0)
                return Results.Problem(statusCode: 409, type: "documenti-mancanti",
                    title: $"Mancano {mancanti.Count} documenti del fascicolo: conferma per consegnare comunque",
                    extensions: new Dictionary<string, object?> { ["documenti"] = mancanti });
        }

        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var da = x.Stato;
        x.Stato = req.Stato;
        switch (req.Stato)
        {
            case StatoCommessa.InLavorazione:
                x.ArrivatoIl ??= oggi;
                if (da == StatoCommessa.Consegnata) x.ConsegnatoIl = null;
                break;
            case StatoCommessa.Consegnata:
                x.ConsegnatoIl = oggi;
                break;
            case StatoCommessa.Annullata:
                x.MotivoAnnullo = Pulito(req.Motivo);
                break;
        }
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    // --- Fasi ---

    private static async Task<IResult> VincoliAsync(int id, int faseId, VincoliFaseRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        if (await db.Commesse.Include(c => c.Fasi).FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x
            || x.Fasi.FirstOrDefault(f => f.Id == faseId) is not { } fase)
            return Results.NotFound();
        if (Chiusa(x)) return Esiti.Conflitto("Le fasi di una commessa consegnata o annullata non si modificano");

        if (req.DipendentePreferitoId is { } preferito && preferito != fase.DipendentePreferitoId
            && await PianificazioneEndpoints.VerificaDipendenteAsync(db, preferito, ct) is not null)
            return Esiti.Campo("dipendentePreferitoId", "Dipendente non valido");
        if (req.DopoFaseId is { } dopo)
        {
            var perId = x.Fasi.ToDictionary(f => f.Id);
            if (!perId.ContainsKey(dopo)) return Esiti.Campo("dopoFaseId", "La fase precedente è di un'altra commessa");
            // Risalendo dalla precedente non si deve tornare a questa fase.
            var visitate = new HashSet<int>();
            for (int? f = dopo; f is { } corrente && visitate.Add(corrente); f = perId[corrente].DopoFaseId)
                if (corrente == faseId) return Esiti.Campo("dopoFaseId", "Le precedenze formerebbero un ciclo");
        }

        fase.NonPrimaDel = req.NonPrimaDel;
        fase.EntroIl = req.EntroIl;
        fase.DipendentePreferitoId = req.DipendentePreferitoId;
        fase.DopoFaseId = req.DopoFaseId;

        // La testata si riscrive: due modifiche insieme non possono creare un ciclo, la seconda riceve 409.
        x.Firma(ctx, false);
        db.Entry(x).Property(p => p.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    private static async Task<IResult> FasiAsync(int id, FasiRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        NotificheLavori notifiche, CancellationToken ct)
    {
        if (await db.Commesse.Include(c => c.Fasi).FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x)
            return Results.NotFound();
        if (Chiusa(x)) return Esiti.Conflitto("Le fasi di una commessa consegnata o annullata non si modificano");

        var prima = x.Fasi.ToDictionary(f => f.Id);
        var lavorazioni = req.Fasi.Select(f => f.TipoLavorazioneId).OfType<int>().Distinct().ToList();
        var valide = await db.TipiLavorazione.Where(t => lavorazioni.Contains(t.Id)).Select(t => t.Id).ToListAsync(ct);
        var nuove = new List<FaseCommessa>();
        for (var i = 0; i < req.Fasi.Count; i++)
        {
            var r = req.Fasi[i];
            if (r.TipoLavorazioneId is { } t && !valide.Contains(t))
                return Esiti.Campo($"fasi[{i}].tipoLavorazioneId", "Lavorazione non valida");
            FaseCommessa fase;
            if (r.Id is { } fid)
            {
                if (!prima.Remove(fid, out fase!)) return Esiti.Campo($"fasi[{i}].id", "Fase non trovata");
            }
            else fase = new FaseCommessa();
            fase.Descrizione = r.Descrizione.Trim();
            fase.MinutiPrevisti = r.MinutiPrevisti;
            fase.TipoLavorazioneId = r.Id is null ? r.TipoLavorazioneId : fase.TipoLavorazioneId ?? r.TipoLavorazioneId;
            fase.Ordine = (short)i;
            nuove.Add(fase);
        }
        // Quelle non più nell'elenco si tolgono.
        // Con la fase se ne vanno i suoi lavori pianificati: chi li aveva viene avvisato.
        var tolte = prima.Keys.ToList();
        var lavoriTolti = (await db.LavoriPianificati.AsNoTracking().Where(l => tolte.Contains(l.FaseId)).ToListAsync(ct))
            .Select(l => ((Istantanea?)Istantanea.Di(l), (Istantanea?)null)).ToList();
        // I testi delle notifiche si leggono dalle fasi: si preparano prima di toglierle.
        var avvisi = await notifiche.PreparaAsync(lavoriTolti, ct);
        foreach (var tolta in prima.Values) x.Fasi.Remove(tolta);
        db.FasiCommessa.RemoveRange(prima.Values);
        foreach (var f in nuove.Where(f => f.Id == 0)) x.Fasi.Add(f);

        x.Firma(ctx, false);
        db.Entry(x).Property(p => p.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await notifiche.ConsegnaAsync(avvisi, ct);
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    // --- Acconti ---

    private static async Task<IResult> AccontiAsync(int id, AccontiRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        if (await db.Commesse.Include(c => c.Rate).FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x)
            return Results.NotFound();
        if (Chiusa(x)) return Esiti.Conflitto("Gli acconti di una commessa consegnata o annullata non si modificano");

        var rate = new List<RataCommessa>();
        for (var i = 0; i < req.Acconti.Count; i++)
        {
            var a = req.Acconti[i];
            rate.Add(new RataCommessa
            {
                Descrizione = a.Descrizione.Trim(), Evento = a.Evento, Percentuale = a.Percentuale,
                Importo = a.Percentuale is { } p ? EsplosoreBudget.Arrotonda(x.RicavoPrevisto * p / 100) : a.Importo!.Value,
                DataPrevista = a.Evento == EventoRata.Data ? a.DataPrevista : null, Ordine = (short)i,
            });
        }
        if (rate.Sum(r => r.Importo) > x.RicavoPrevisto)
            return Esiti.Campo("acconti", "Gli acconti superano il ricavo previsto");

        db.RateCommessa.RemoveRange(x.Rate);
        x.Rate.Clear();
        x.Rate.AddRange(rate);
        x.Firma(ctx, false);
        db.Entry(x).Property(p => p.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    // --- Varianti ---

    private static async Task<IResult> VarianteAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x)
            return Results.NotFound();
        if (Chiusa(x)) return Esiti.Conflitto("Una commessa consegnata o annullata non ha varianti");
        return await PreventiviEndpoints.CreaVarianteAsync(x, db, ctx, azienda, clock, ct);
    }

    /// <summary>
    /// All'accettazione di una variante: le sue voci (anche con segno negativo) si aggiungono al budget, ricavo e costo
    /// si sommano, le fasi si aggiornano e gli acconti in percentuale si ricalcolano.
    /// </summary>
    internal static async Task<IResult?> ApplicaVarianteAsync(Preventivo variante, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var x = await db.Commesse.Include(c => c.Fasi).Include(c => c.Rate)
            .FirstOrDefaultAsync(c => c.Id == variante.CommessaId, ct);
        if (x is null) return Esiti.Campo("commessaId", "Commessa non valida");
        if (Chiusa(x)) return Esiti.Conflitto("La commessa è consegnata o annullata: la variante non si può accettare");

        var esplosione = await EsplosioneAsync(db, variante, ct);
        AggiungiVoci(x, variante.Id, esplosione);
        x.CostoPreventivato += variante.CostoTotale;
        x.RicavoPrevisto += variante.Imponibile;

        foreach (var f in esplosione.Fasi)
        {
            var esistente = x.Fasi.FirstOrDefault(z => z.TipoLavorazioneId == f.TipoLavorazioneId
                && string.Equals(z.Descrizione, f.Descrizione, StringComparison.OrdinalIgnoreCase));
            if (esistente is not null) esistente.MinutiPrevisti = Math.Max(0, esistente.MinutiPrevisti + f.Minuti);
            else if (f.Minuti > 0)
                x.Fasi.Add(new FaseCommessa
                {
                    TipoLavorazioneId = f.TipoLavorazioneId, Descrizione = f.Descrizione, MinutiPrevisti = f.Minuti,
                    Ordine = (short)(x.Fasi.Count == 0 ? 0 : x.Fasi.Max(z => z.Ordine) + 1),
                });
        }
        foreach (var r in x.Rate.Where(r => r.Percentuale is not null))
            r.Importo = EsplosoreBudget.Arrotonda(x.RicavoPrevisto * r.Percentuale!.Value / 100);
        if (x.Rate.Sum(r => r.Importo) > x.RicavoPrevisto)
            return Esiti.Conflitto("Con questa variante gli acconti supererebbero il ricavo previsto: rivedi gli acconti della commessa");

        x.Firma(ctx, false);
        db.Entry(x).Property(p => p.ModificatoIl).IsModified = true;
        return null;
    }

    // --- Conferma d'ordine ---

    private static string NomeConferma(Commessa x) => $"Conferma d'ordine {x.Numero}-{x.Anno}.pdf";

    private static async Task<IResult> ConfermaAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, IGeneratorePdf generatore, IArchivioFile archivio,
        ILogger<Commessa> log, CancellationToken ct)
    {
        if (await db.Commesse.FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.PreventivoId is null) return Esiti.Conflitto("La commessa non ha un preventivo da confermare");
        if (x.Stato == StatoCommessa.Annullata) return Esiti.Conflitto("La commessa è annullata");

        var documento = await DocumentoConfermaAsync(x, db, azienda.Id, clock, ct);
        var vecchia = x.ChiaveConferma;
        var chiave = $"documenti/{azienda.Id}/conferme/{x.Anno}-{x.Numero}-{Guid.NewGuid():N}.pdf";
        using (var contenuto = new MemoryStream(generatore.ConfermaOrdine(documento)))
            await archivio.SalvaAsync(chiave, contenuto, "application/pdf", ct);
        x.ChiaveConferma = chiave;
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto)
        {
            await ProvaEliminaAsync(archivio, chiave, log, ct);
            return conflitto;
        }
        // La conferma precedente non serve più: si toglie solo a salvataggio riuscito, senza far fallire la richiesta.
        if (vecchia is not null) await ProvaEliminaAsync(archivio, vecchia, log, ct);
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    /// <summary>Pulizia dell'archivio dopo un'operazione già riuscita: un errore si registra ma non fa fallire la richiesta.</summary>
    internal static async Task ProvaEliminaAsync(IArchivioFile archivio, string chiave, ILogger log, CancellationToken ct)
    {
        try { await archivio.EliminaAsync(chiave, ct); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "Impossibile eliminare il file {Chiave} dall'archivio", chiave);
        }
    }

    private static async Task<IResult> ScaricaConfermaAsync(int id, AllestimentiDbContext db, IArchivioFile archivio,
        CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.ChiaveConferma is not { } chiave) return Results.NotFound();
        var url = await archivio.UrlFirmatoAsync(chiave, PreventiviEndpoints.DurataUrl, ct);
        if (!url.IsFile) return Results.Ok(new { url = url.AbsoluteUri });
        return await archivio.LeggiAsync(chiave, ct) is { } file
            ? Results.File(file, "application/pdf", NomeConferma(x))
            : Results.NotFound();
    }

    /// <summary>Lavori, totali, acconti e date: il modello non ha campi per costi né margine.</summary>
    private static async Task<DocumentoConfermaOrdine> DocumentoConfermaAsync(Commessa x, AllestimentiDbContext db,
        int aziendaId, TimeProvider clock, CancellationToken ct)
    {
        var a = await db.Aziende.AsNoTracking().FirstAsync(z => z.Id == aziendaId, ct);
        var logo = await db.LoghiAzienda.AsNoTracking().Select(l => l.Contenuto).FirstOrDefaultAsync(ct);
        var s = await db.Soggetti.AsNoTracking().FirstAsync(z => z.Id == x.SoggettoId, ct);
        var v = x.VeicoloId is { } vid ? await db.Veicoli.AsNoTracking().FirstAsync(z => z.Id == vid, ct) : null;
        var rate = await db.RateCommessa.AsNoTracking().Where(r => r.CommessaId == x.Id).OrderBy(r => r.Ordine).ToListAsync(ct);
        var oggi = await db.OggiAsync(aziendaId, clock, ct);

        var preventivi = await db.Preventivi.AsNoTracking().Include(p => p.Sezioni).ThenInclude(z => z.Righe)
            .AsSplitQuery()
            .Where(p => (p.Id == x.PreventivoId || p.CommessaId == x.Id) && p.Stato == StatoPreventivo.Accettato)
            .OrderBy(p => p.CommessaId == null ? 0 : 1).ThenBy(p => p.Anno).ThenBy(p => p.Numero)
            .ToListAsync(ct);
        var lavori = new List<RigaConfermaPdf>();
        foreach (var p in preventivi)
        {
            if (p.CommessaId is not null) lavori.Add(new($"Variante: {p.Oggetto}", null, 0, 0));
            foreach (var sezione in p.Sezioni.Where(z => !z.Facoltativa || z.Selezionata).OrderBy(z => z.Ordine))
                foreach (var r in sezione.Righe.Where(r => r.Tipo != TipoRiga.Nota).OrderBy(r => r.Ordine))
                    lavori.Add(new(r.Descrizione, r.UnitaMisura, r.Quantita, r.Importo));
        }

        static string Unisci(string separatore, params string?[] parti)
            => string.Join(separatore, parti.Where(p => !string.IsNullOrWhiteSpace(p)));
        static List<string> Righe(params string?[] righe) => [.. righe.OfType<string>().Where(r => r.Length > 0)];
        static string? Con(string etichetta, string? valore)
            => string.IsNullOrWhiteSpace(valore) ? null : $"{etichetta} {valore}";

        var intestazione = new IntestazionePdf(a.RagioneSociale, Righe(
            a.SedeVia,
            Unisci(" ", a.SedeCap, a.SedeComune, a.SedeProvincia is null ? null : $"({a.SedeProvincia})"),
            Unisci(" · ", Con("P.IVA", a.PartitaIva), Con("C.F.", a.CodiceFiscale)),
            Unisci(" · ", Con("Tel.", a.Telefono), a.Email, Con("PEC", a.Pec))), logo);
        var destinatario = Righe(
            s.Via,
            Unisci(" ", s.Cap, s.Comune, s.Provincia is null ? null : $"({s.Provincia})"),
            Con("P.IVA", s.PartitaIva),
            Con("C.F.", s.CodiceFiscale));

        var iva = preventivi.Sum(p => p.Iva);
        var acconti = rate.Sum(r => r.Importo);
        return new DocumentoConfermaOrdine(intestazione, $"{x.Numero}/{x.Anno}", oggi, s.NomeCompleto, destinatario,
            v is null ? null : Unisci(" · ", Unisci(" ", v.Marca, v.Modello, v.Versione), Con("targa", v.Targa),
                v.Targa is null ? Con("telaio", v.Telaio) : null),
            x.Titolo, lavori, x.RicavoPrevisto, iva, x.RicavoPrevisto + iva,
            [
                .. rate.Select(r => new AccontoPdf(r.Descrizione, r.Evento switch
                {
                    EventoRata.Conferma => "alla conferma",
                    EventoRata.Arrivo => "all'arrivo del veicolo",
                    _ => r.DataPrevista is { } d ? $"entro il {d:dd/MM/yyyy}" : "",
                }, r.Importo)),
            ],
            x.RicavoPrevisto - acconti, x.ArrivoPrevisto, x.ConsegnaPrevista, a.Iban, a.NotePiePagina);
    }
}
