using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Pdf;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione/acquisti: cosa ordinare e ordini ai fornitori.</summary>
public static partial class AcquistiEndpoints
{
    private const string Cambiato = "L'ordine è cambiato nel frattempo: ricaricalo";
    private const string SolaLettura = "Solo un ordine in bozza si può modificare";
    private const decimal ImportoMassimo = 9_999_999_999.99m;

    private static readonly Ordinamenti<OrdineFornitore> Ordinamenti = new Ordinamenti<OrdineFornitore>(x => x.Id)
        .Campo("numero", x => x.Anno * 1_000_000L + x.Numero)
        .Campo("data", x => x.Data)
        .Campo("consegnaPrevista", x => x.ConsegnaPrevista)
        .Campo("totale", x => x.Totale);

    public static void MapAcquisti(this RouteGroupBuilder g)
    {
        g.MapGet("/da-ordinare", async (AllestimentiDbContext db, CancellationToken ct) =>
            Results.Ok(await db.FabbisognoAsync(ct)));
        g.MapGet("/commesse/{id:int}", CommessaAsync);

        g.MapGet("/ordini", ElencoAsync);
        g.MapGet("/ordini/riga", RigaAsync);
        g.MapGet("/ordini/{id:int}", async (int id, AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock,
                CancellationToken ct) =>
            await SchedaAsync(db, id, azienda.Id, clock, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/ordini", CreaAsync).Valida<OrdineRequest>();
        g.MapPost("/ordini/da-fabbisogno", DaFabbisognoAsync).Valida<OrdineDaFabbisognoRequest>();
        g.MapPut("/ordini/{id:int}", SalvaAsync).Valida<OrdineRequest>();
        g.MapDelete("/ordini/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.OrdiniFornitore.FirstOrDefaultAsync(o => o.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Stato != StatoOrdine.Bozza) return Esiti.Conflitto("Si elimina solo una bozza");
            db.OrdiniFornitore.Remove(x);
            return await db.SalvaOConflittoAsync(Cambiato, ct) ?? Results.NoContent();
        });
        g.MapPost("/ordini/{id:int}/invia", InviaAsync);
        g.MapPost("/ordini/{id:int}/chiudi", ChiudiAsync);
        g.MapPost("/ordini/{id:int}/annulla", AnnullaAsync);
        g.MapGet("/ordini/{id:int}/pdf", PdfAsync);

        MapArrivi(g);
    }

    // --- Elenco e scheda ---

    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] string? stato,
        [FromQuery] int? fornitoreId, [FromQuery] bool? inRitardo, AllestimentiDbContext db, IAziendaCorrente azienda,
        TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var q = db.OrdiniFornitore.AsNoTracking();
        if (stato is not null)
        {
            if (!Enum.TryParse<StatoOrdine>(stato, out var s) || !Enum.IsDefined(s))
                return Esiti.Campo("stato", "Stato non riconosciuto");
            q = q.Where(x => x.Stato == s);
        }
        if (fornitoreId is { } f) q = q.Where(x => x.FornitoreId == f);
        // Un ordine inviato ha per forza quantità che mancano: completo diventa Chiuso.
        if (inRitardo == true) q = q.Where(x => x.Stato == StatoOrdine.Inviato && x.ConsegnaPrevista < oggi);

        var numero = int.TryParse(p.Q?.Trim(), out var n) ? n : (int?)null;
        q = q.CercaOAnche(p.Q,
            modello => x => x.Numero == numero || db.Soggetti.Any(s => s.Id == x.FornitoreId && EF.Functions.ILike(
                AllestimentiDbContext.SenzaAccenti(s.NomeCompleto), AllestimentiDbContext.SenzaAccenti(modello), @"\")),
            x => x.Note);

        return await q.PaginaAsync(p with { Ordina = p.Ordina ?? "-numero" }, Ordinamenti, x => new OrdineElencoDto(
            x.Id, x.Anno, x.Numero, x.Stato, x.FornitoreId,
            db.Soggetti.Where(s => s.Id == x.FornitoreId).Select(s => s.NomeCompleto).First(),
            x.Data, x.ConsegnaPrevista, x.Totale, x.Stato == StatoOrdine.Inviato && x.ConsegnaPrevista < oggi,
            x.Stato == StatoOrdine.Inviato && db.ArriviMerce.Any(a => a.OrdineId == x.Id && !a.Annullato)), ct);
    }

    private static async Task<OrdineDto?> SchedaAsync(AllestimentiDbContext db, int id, int aziendaId,
        TimeProvider clock, CancellationToken ct)
    {
        var letto = await db.OrdiniFornitore.AsNoTracking().Where(o => o.Id == id)
            .Select(o => new { o, Xmin = EF.Property<uint>(o, AllestimentiDbContext.Xmin) })
            .FirstOrDefaultAsync(ct);
        if (letto is null) return null;
        var x = letto.o;
        var righe = await db.OrdiniFornitore.AsNoTracking().Where(o => o.Id == id).SelectMany(o => o.Righe)
            .OrderBy(r => r.Ordine).ToListAsync(ct);
        var idArticoli = righe.Select(r => r.ArticoloId).OfType<int>().Distinct().ToList();
        var articoli = await db.Articoli.AsNoTracking().Where(a => idArticoli.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => new { a.Codice, a.GestitoAMagazzino }, ct);
        var idCommesse = righe.Select(r => r.CommessaId).OfType<int>().Distinct().ToList();
        var commesse = await db.Commesse.AsNoTracking().Where(c => idCommesse.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => $"{c.Numero}/{c.Anno}", ct);
        var ricevuto = await db.RicevutoAsync([id], ct);
        var arrivi = await db.ArriviMerce.AsNoTracking().Include(a => a.Righe).Where(a => a.OrdineId == id)
            .OrderBy(a => a.Data).ThenBy(a => a.Id).ToListAsync(ct);
        var autori = await CommesseEndpoints.NomiDipendentiAsync(db,
            [.. arrivi.Select(a => a.CreatoDaId).OfType<int>().Distinct()], ct);
        var fornitore = await db.Soggetti.Where(s => s.Id == x.FornitoreId).Select(s => s.NomeCompleto).FirstAsync(ct);
        var oggi = await db.OggiAsync(aziendaId, clock, ct);
        var descrizioni = righe.ToDictionary(r => r.Id, r => r.Descrizione);

        return new OrdineDto(x.Id, x.Anno, x.Numero, x.Stato, x.FornitoreId, fornitore, x.Data, x.ConsegnaPrevista, x.Note,
            x.Totale, x.InviatoIl, x.Stato == StatoOrdine.Inviato && x.ConsegnaPrevista < oggi, letto.Xmin,
            [
                .. righe.Select(r =>
                {
                    var a = r.ArticoloId is { } aid ? articoli[aid] : null;
                    return new RigaOrdineDto(r.Id, r.ArticoloId, a?.Codice, a?.GestitoAMagazzino ?? false, r.CommessaId,
                        r.CommessaId is { } c ? commesse.GetValueOrDefault(c) : null, r.CodiceFornitore, r.Descrizione,
                        r.UnitaMisura, r.Quantita, r.PrezzoUnitario, r.ScontoPercento, r.Importo,
                        ricevuto.GetValueOrDefault(r.Id),
                        CalcolatoreAcquisti.CostoNetto(r.PrezzoUnitario, r.ScontoPercento));
                }),
            ],
            [
                .. arrivi.Select(a => new ArrivoDto(a.Id, a.Data, a.RiferimentoDdt, a.Annullato,
                    a.CreatoDaId is { } d ? autori.GetValueOrDefault(d) : null, a.CreatoIl,
                    [.. a.Righe.OrderBy(r => r.Id).Select(r => new RigaArrivoDto(r.RigaOrdineId,
                        descrizioni[r.RigaOrdineId], r.Quantita, r.CostoUnitario))])),
            ]);
    }

    // --- Proposte di riga ---

    private sealed record Proposta(string Codice, string Descrizione, string Unita, string? CodiceFornitore, decimal Prezzo);

    /// <summary>Prezzo del fornitore; se non c'è, il costo dell'articolo; se è sconosciuto, 0.</summary>
    private static async Task<Proposta?> ProponiAsync(AllestimentiDbContext db, int articoloId, int fornitoreId,
        CancellationToken ct)
    {
        var a = await db.Articoli.AsNoTracking().Where(x => x.Id == articoloId)
            .Select(x => new
            {
                x.Codice, x.Descrizione, x.Costo,
                Unita = db.UnitaMisura.Where(u => u.Id == x.UnitaMisuraId).Select(u => u.Sigla).First(),
            }).FirstOrDefaultAsync(ct);
        if (a is null) return null;
        var f = await db.ArticoliFornitori.AsNoTracking()
            .FirstOrDefaultAsync(x => x.ArticoloId == articoloId && x.SoggettoId == fornitoreId, ct);
        return new Proposta(a.Codice, a.Descrizione, a.Unita, f?.CodiceFornitore, f?.Prezzo ?? a.Costo ?? 0);
    }

    private static async Task<IResult> RigaAsync([FromQuery] int articoloId, [FromQuery] int fornitoreId,
        AllestimentiDbContext db, CancellationToken ct)
        => await ProponiAsync(db, articoloId, fornitoreId, ct) is { } p
            ? Results.Ok(new RigaOrdinePropostaDto(articoloId, p.Codice, p.Descrizione, p.Unita, p.CodiceFornitore, p.Prezzo))
            : Results.NotFound();

    // --- Bozza ---

    private static async Task<IResult> CreaAsync(OrdineRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var x = new OrdineFornitore { Data = req.Data ?? await db.OggiAsync(azienda.Id, clock, ct) };
        if (await ApplicaAsync(x, req, db, ct) is { } errore) return errore;
        return await InserisciAsync(x, db, ctx, azienda.Id, clock, ct);
    }

    private static async Task<IResult> InserisciAsync(OrdineFornitore x, AllestimentiDbContext db, ContestoRichiesta ctx,
        int aziendaId, TimeProvider clock, CancellationToken ct)
    {
        x.Firma(ctx, true);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        x.Anno = (short)x.Data.Year;
        x.Numero = await db.ProssimoNumeroAsync(aziendaId, TipoDocumento.OrdineFornitore, x.Anno, ct);
        db.OrdiniFornitore.Add(x);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, x.Id, aziendaId, clock, ct));
    }

    private static async Task<IResult> DaFabbisognoAsync(OrdineDaFabbisognoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var fabbisogno = (await db.FabbisognoAsync(ct)).SelectMany(g => g.Righe).ToDictionary(r => r.ArticoloId);
        var righe = new List<RigaOrdineRequest>();
        for (var i = 0; i < req.Righe!.Count; i++)
        {
            var r = req.Righe[i];
            if (!await db.Articoli.AnyAsync(a => a.Id == r.ArticoloId, ct))
                return Esiti.Campo($"righe[{i}].articoloId", "Articolo non valido");
            var quantita = r.Quantita ?? fabbisogno.GetValueOrDefault(r.ArticoloId)?.DaOrdinare;
            if (quantita is null)
                return Esiti.Campo($"righe[{i}].quantita", "Non c'è nulla da ordinare: indica la quantità");
            righe.Add(new RigaOrdineRequest(r.ArticoloId, null, null, null, null, quantita.Value, null));
        }

        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var idArticoli = righe.Select(r => r.ArticoloId!.Value).ToList();
        var giorni = await db.ArticoliFornitori
            .Where(f => f.SoggettoId == req.FornitoreId && idArticoli.Contains(f.ArticoloId))
            .MaxAsync(f => f.GiorniConsegna, ct);
        var x = new OrdineFornitore { Data = oggi };
        var richiesta = new OrdineRequest(req.FornitoreId, oggi, giorni is { } g ? oggi.AddDays(g) : null, null, righe);
        if (await ApplicaAsync(x, richiesta, db, ct) is { } errore) return errore;
        return await InserisciAsync(x, db, ctx, azienda.Id, clock, ct);
    }

    private static async Task<IResult> SalvaAsync(int id, OrdineRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoOrdine.Bozza) return Esiti.Conflitto(SolaLettura);
        var voce = db.Entry(x);
        if (voce.Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiato);

        x.Data = req.Data ?? x.Data;
        if (await ApplicaAsync(x, req, db, ct) is { } errore) return errore;
        x.Firma(ctx, false);
        // La testata si riscrive anche se cambiano solo le righe: così xmin avanza sempre.
        voce.Property(o => o.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static Task<OrdineFornitore?> CaricaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => db.OrdiniFornitore.Include(o => o.Righe).FirstOrDefaultAsync(o => o.Id == id, ct);

    /// <summary>
    /// Controlla i riferimenti, copia i valori mancanti e ricalcola gli importi. Le righe si riscrivono tutte: una bozza
    /// non ha arrivi che le citano.
    /// </summary>
    private static async Task<IResult?> ApplicaAsync(OrdineFornitore x, OrdineRequest req, AllestimentiDbContext db,
        CancellationToken ct)
    {
        // Un fornitore o un articolo disattivato resta sull'ordine che lo ha già.
        if (!await db.Soggetti.AnyAsync(s => s.Id == req.FornitoreId && s.Fornitore
                && (s.Attivo || s.Id == x.FornitoreId), ct))
            return Esiti.Campo("fornitoreId", "Fornitore non valido");
        if (req.ConsegnaPrevista < x.Data)
            return Esiti.Campo("consegnaPrevista", "La consegna non può essere prima della data dell'ordine");
        var articoliUsati = x.Righe.Select(r => r.ArticoloId).ToHashSet();
        var commesseUsate = x.Righe.Select(r => r.CommessaId).ToHashSet();

        var nuove = new List<RigaOrdineFornitore>();
        var richieste = req.Righe ?? [];
        for (var i = 0; i < richieste.Count; i++)
        {
            var r = richieste[i];
            string Campo(string nome) => $"righe[{i}].{nome}";
            Proposta? proposta = null;
            if (r.ArticoloId is { } articolo)
            {
                if (!articoliUsati.Contains(articolo) && !await db.Articoli.AnyAsync(a => a.Id == articolo && a.Attivo, ct))
                    return Esiti.Campo(Campo("articoloId"), "Articolo non valido");
                proposta = await ProponiAsync(db, articolo, req.FornitoreId, ct);
                if (proposta is null) return Esiti.Campo(Campo("articoloId"), "Articolo non valido");
            }
            if (r.CommessaId is { } commessa && !commesseUsate.Contains(commessa)
                && !await db.Commesse.AnyAsync(c => c.Id == commessa && c.Stato != StatoCommessa.Annullata, ct))
                return Esiti.Campo(Campo("commessaId"), "Commessa non valida");

            var riga = new RigaOrdineFornitore
            {
                ArticoloId = r.ArticoloId,
                CommessaId = r.CommessaId,
                CodiceFornitore = CommesseEndpoints.Pulito(r.CodiceFornitore) ?? proposta?.CodiceFornitore,
                Descrizione = CommesseEndpoints.Pulito(r.Descrizione) ?? proposta!.Descrizione,
                UnitaMisura = CommesseEndpoints.Pulito(r.UnitaMisura) ?? proposta?.Unita,
                Quantita = r.Quantita,
                PrezzoUnitario = r.PrezzoUnitario ?? proposta?.Prezzo ?? 0,
                ScontoPercento = r.ScontoPercento,
                Ordine = (short)i,
            };
            try
            {
                riga.Importo = CalcolatoreAcquisti.Importo(riga.Quantita, riga.PrezzoUnitario, riga.ScontoPercento);
            }
            catch (OverflowException)
            {
                return Esiti.Campo("righe", "Importi troppo grandi");
            }
            nuove.Add(riga);
        }
        var totale = nuove.Sum(r => r.Importo);
        if (totale > ImportoMassimo) return Esiti.Campo("righe", "Importi troppo grandi");

        x.FornitoreId = req.FornitoreId;
        x.ConsegnaPrevista = req.ConsegnaPrevista;
        x.Note = CommesseEndpoints.Pulito(req.Note);
        x.Totale = totale;
        x.Righe.Clear();
        x.Righe.AddRange(nuove);
        return null;
    }

    // --- Stati ---

    private static async Task<IResult> InviaAsync(int id, InviaOrdineRequest? req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, IGeneratorePdf generatore,
        IArchivioFile archivio, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoOrdine.Bozza) return Esiti.Conflitto("Si invia solo una bozza");
        if (req?.Xmin is { } visto && db.Entry(x).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != visto)
            return Esiti.Conflitto(Cambiato);
        if (x.Righe.Count == 0) return Esiti.Campo("righe", "L'ordine è vuoto: aggiungi almeno una riga");

        x.Stato = StatoOrdine.Inviato;
        x.InviatoIl = clock.GetUtcNow();
        x.Firma(ctx, false);
        // Il file si scrive prima del commit: se il salvataggio fallisce resta solo un file orfano.
        var pdf = generatore.OrdineFornitore(await DocumentoAsync(x, db, azienda.Id, bozza: false, ct));
        var chiave = $"documenti/{azienda.Id}/ordini-fornitori/{x.Anno}-{x.Numero}-{Guid.NewGuid():N}.pdf";
        using (var contenuto = new MemoryStream(pdf))
            await archivio.SalvaAsync(chiave, contenuto, "application/pdf", ct);
        x.ChiavePdf = chiave;
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static async Task<IResult> ChiudiAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.OrdiniFornitore.FirstOrDefaultAsync(o => o.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoOrdine.Inviato) return Esiti.Conflitto("Si chiude solo un ordine inviato");
        x.Stato = StatoOrdine.Chiuso;
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static async Task<IResult> AnnullaAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Bloccato: un arrivo registrato nello stesso momento aspetta, e poi trova l'ordine annullato.
        await BloccaOrdineAsync(db, azienda.Id, id, ct);
        if (await db.OrdiniFornitore.FirstOrDefaultAsync(o => o.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.Stato == StatoOrdine.Annullato) return Esiti.Conflitto("L'ordine è già annullato");
        if (await db.ArriviMerce.AnyAsync(a => a.OrdineId == id && !a.Annullato, ct))
            return Esiti.Conflitto("È già arrivata della merce: chiudi l'ordine invece di annullarlo");
        x.Stato = StatoOrdine.Annullato;
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static Task BloccaOrdineAsync(AllestimentiDbContext db, int aziendaId, int id, CancellationToken ct)
        => db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "OrdiniFornitore" WHERE "Id" = {id} AND "AziendaId" = {aziendaId} FOR UPDATE""", ct);

    // --- PDF ---

    private static string NomeFile(OrdineFornitore x) => $"Ordine {x.Numero}-{x.Anno}.pdf";

    /// <summary>Il documento inviato è quello conservato; una bozza si genera al momento e non si conserva.</summary>
    private static async Task<IResult> PdfAsync(int id, AllestimentiDbContext db, IAziendaCorrente azienda,
        IGeneratorePdf generatore, IArchivioFile archivio, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.ChiavePdf is not { } chiave)
            return Results.File(generatore.OrdineFornitore(await DocumentoAsync(x, db, azienda.Id, bozza: true, ct)),
                "application/pdf", NomeFile(x));

        var url = await archivio.UrlFirmatoAsync(chiave, PreventiviEndpoints.DurataUrl, ct);
        if (!url.IsFile) return Results.Ok(new { url = url.AbsoluteUri });
        // Archivio locale (sviluppo e test): un percorso su disco non si apre dal browser.
        return await archivio.LeggiAsync(chiave, ct) is { } file
            ? Results.File(file, "application/pdf", NomeFile(x))
            : Results.NotFound();
    }

    private static async Task<DocumentoOrdineFornitore> DocumentoAsync(OrdineFornitore x, AllestimentiDbContext db,
        int aziendaId, bool bozza, CancellationToken ct)
    {
        var a = await db.Aziende.AsNoTracking().FirstAsync(z => z.Id == aziendaId, ct);
        var logo = await db.LoghiAzienda.AsNoTracking().Select(l => l.Contenuto).FirstOrDefaultAsync(ct);
        var s = await db.Soggetti.AsNoTracking().FirstAsync(z => z.Id == x.FornitoreId, ct);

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
            Con("P.IVA", s.PartitaIva));

        return new DocumentoOrdineFornitore(intestazione, $"{x.Numero}/{x.Anno}", x.Data, bozza, s.NomeCompleto,
            destinatario, x.ConsegnaPrevista,
            [.. x.Righe.OrderBy(r => r.Ordine).Select(r => new RigaOrdinePdf(r.CodiceFornitore, r.Descrizione,
                r.UnitaMisura, r.Quantita, r.PrezzoUnitario, r.ScontoPercento, r.Importo))],
            x.Totale, x.Note, a.NotePiePagina);
    }

    // --- Scheda commessa ---

    private static async Task<IResult> CommessaAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        var stato = await db.Commesse.Where(c => c.Id == id).Select(c => (StatoCommessa?)c.Stato).FirstOrDefaultAsync(ct);
        if (stato is null) return Results.NotFound();

        var materiali = new List<MaterialeMancanteDto>();
        // Una commessa chiusa non aspetta più materiali.
        if (MagazzinoEndpoints.CommesseAperte.Contains(stato.Value))
        {
            var idVoci = await db.VociBudget
                .Where(v => v.CommessaId == id && v.Tipo == TipoVoceBudget.Materiale && v.ArticoloId != null)
                .Select(v => v.ArticoloId!.Value).Distinct().ToListAsync(ct);
            var articoli = await db.Articoli.AsNoTracking().Where(a => idVoci.Contains(a.Id) && a.GestitoAMagazzino)
                .OrderBy(a => a.Codice)
                .Select(a => new
                {
                    a.Id, a.Codice, a.Descrizione,
                    Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
                    Giacenza = db.SaldiMagazzino.Where(s => s.ArticoloId == a.Id).Select(s => (decimal?)s.Giacenza)
                        .FirstOrDefault() ?? 0,
                }).ToListAsync(ct);
            var ids = articoli.Select(a => a.Id).ToList();
            var daPrelevare = (await MagazzinoEndpoints.ImpegniAsync(db, ids, ct)).Where(x => x.CommessaId == id)
                .ToDictionary(x => x.ArticoloId, x => x.Previsto - x.Prelevato);
            var inArrivo = await db.InArrivoAsync(ids, ct);
            materiali =
            [
                .. articoli.Where(a => daPrelevare.GetValueOrDefault(a.Id) > 0).Select(a =>
                {
                    var serve = daPrelevare[a.Id];
                    var arrivo = inArrivo.GetValueOrDefault(a.Id);
                    return new MaterialeMancanteDto(a.Id, a.Codice, a.Descrizione, a.Unita, serve, a.Giacenza,
                        arrivo.Quantita, arrivo.Consegna, Math.Max(0, serve - Math.Max(0, a.Giacenza)));
                }),
            ];
        }

        var righe = await (from o in db.OrdiniFornitore.AsNoTracking()
                           from r in o.Righe
                           join s in db.Soggetti on o.FornitoreId equals s.Id
                           where r.CommessaId == id && o.Stato != StatoOrdine.Annullato
                           orderby o.Anno, o.Numero, r.Ordine
                           select new
                           {
                               o.Id, o.Anno, o.Numero, o.Stato, s.NomeCompleto, RigaId = r.Id, r.Descrizione,
                               r.UnitaMisura, r.Quantita, o.ConsegnaPrevista,
                           }).ToListAsync(ct);
        var ricevuto = await db.RicevutoAsync([.. righe.Select(r => r.Id).Distinct()], ct);
        return Results.Ok(new AcquistiCommessaDto(materiali,
            [.. righe.Select(r => new OrdinatoCommessaDto(r.Id, r.Anno, r.Numero, r.Stato, r.NomeCompleto, r.Descrizione,
                r.UnitaMisura, r.Quantita, ricevuto.GetValueOrDefault(r.RigaId), r.ConsegnaPrevista))]));
    }
}
