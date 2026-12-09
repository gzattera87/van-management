using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti ---

public record ChiudiRequest(bool ConfermaAnomalie);
public record RiapriRequest(string? Motivo);
public record FatturazioneRequest(StatoFatturazione Stato, string? NumeroFattura, DateOnly? DataFattura, string? Note);

public record MeseAnnoDto(int Mese, StatoPeriodo Stato, int Interventi, int Minuti, decimal Imponibile, int ClientiDaFatturare,
    int ClientiTotaleCambiato);
public record RegistroPeriodoDto(StatoPeriodo DaStato, StatoPeriodo AStato, string? Motivo, string Dipendente, DateTimeOffset Il);
public record KpiMeseDto(int Interventi, int Minuti, int Clienti, int Dipendenti, decimal Imponibile);
public record PeriodoDto(int Anno, int Mese, StatoPeriodo Stato, DateTimeOffset? ChiusoIl, List<RegistroPeriodoDto> Registro,
    KpiMeseDto Kpi, List<AnomaliaDto> Anomalie, int AnomalieIgnorate, int ClientiFatturati, int ClientiDaFatturare);
public record StatoMeseDto(int Anno, int Mese, StatoPeriodo Stato, bool Modificabile);

public record CanoneMeseRequest(decimal? Importo);

public sealed class CanoneMeseValidator : AbstractValidator<CanoneMeseRequest>
{
    public CanoneMeseValidator()
    {
        RuleFor(x => x.Importo).Importo(12, 2);
    }
}

public sealed class RiapriValidator : AbstractValidator<RiapriRequest>
{
    public RiapriValidator()
    {
        RuleFor(x => x.Motivo).Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Indica il motivo della riapertura")
            .MaximumLength(500);
    }
}

public sealed class FatturazioneValidator : AbstractValidator<FatturazioneRequest>
{
    public FatturazioneValidator()
    {
        RuleFor(x => x.Stato).IsInEnum();
        When(x => x.Stato == StatoFatturazione.Fatturato, () =>
        {
            RuleFor(x => x.NumeroFattura).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Indica il numero della fattura");
            RuleFor(x => x.DataFattura).NotNull().WithMessage("Indica la data della fattura");
        });
        RuleFor(x => x.NumeroFattura).MaximumLength(30);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

// --- Endpoint ---

public static class PeriodiEndpoints
{
    public const string AvviaPrimaLaVerifica = "Avvia prima la verifica";
    public const string ChiudiPrimaIlMese = "Chiudi prima il mese";
    public const string AnomalieDaConfermare = "Ci sono anomalie da confermare";

    /// <summary>/aziende/{aziendaId}/periodi: stato del mese per la UI di tutti (mostra "Mese chiuso alle modifiche").</summary>
    public static void MapPeriodiOperatore(this RouteGroupBuilder g)
    {
        g.MapGet("/{anno:int}/{mese:int}", async (int anno, int mese, IStatoPeriodo periodi, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            var stato = await periodi.StatoDiAsync(new DateOnly(anno, mese, 1), ct);
            return Results.Ok(new StatoMeseDto(anno, mese, stato, RegolePeriodo.PuoModificare(stato, ctx.Ruolo)));
        });
    }

    /// <summary>/aziende/{aziendaId}/admin/periodi: stati, verifica, ricalcolo, chiusura, report e fatturazione.</summary>
    public static void MapPeriodi(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (int? anno, RapportiniDbContext db, IStatoPeriodo periodi, TimeProvider clock, CancellationToken ct) =>
        {
            var a = anno ?? ValidatoreIntervento.OggiIn(clock).Year;
            if (a is < 2000 or > 2100) return Esiti.Campo("anno", "Anno non valido");
            var dal = new DateOnly(a, 1, 1);
            var al = new DateOnly(a, 12, 31);
            var stati = await db.PeriodiMensili.AsNoTracking().Where(p => p.Anno == a).ToDictionaryAsync(p => (int)p.Mese, p => p.Stato, ct);
            var interventi = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
                .GroupBy(i => i.Data.Month)
                .Select(x => new { Mese = x.Key, N = x.Count(), Minuti = x.Sum(i => i.MinutiTotali), Imp = x.Sum(i => i.ImportoTotale) })
                .ToDictionaryAsync(x => x.Mese, ct);
            var salvati = await db.ReportClientiMese.AsNoTracking().Where(r => r.PeriodoMensile!.Anno == a)
                .Select(r => new { Mese = (int)r.PeriodoMensile!.Mese, r.StatoFatturazione, r.Totale, r.TotaleFatturato })
                .ToListAsync(ct);
            var mesi = Enumerable.Range(1, 12).Select(m =>
            {
                var stato = stati.GetValueOrDefault(m, StatoPeriodo.Aperto);
                var i = interventi.GetValueOrDefault(m);
                var s = salvati.Where(x => x.Mese == m).ToList();
                return new MeseAnnoDto(m, stato, i?.N ?? 0, i?.Minuti ?? 0, i?.Imp ?? 0,
                    stato == StatoPeriodo.Chiuso ? s.Count(x => x.StatoFatturazione == StatoFatturazione.DaFatturare) : 0,
                    s.Count(x => x.StatoFatturazione == StatoFatturazione.Fatturato && x.TotaleFatturato != x.Totale));
            }).ToList();
            return Results.Ok(mesi);
        });

        g.MapGet("/{anno:int}/{mese:int}", async (int anno, int mese, RapportiniDbContext db, VerificaMeseService verifica,
            IStatoPeriodo periodi, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            var p = await db.PeriodiMensili.AsNoTracking().Include(x => x.Registro).ThenInclude(r => r.Dipendente)
                .FirstOrDefaultAsync(x => x.Anno == anno && x.Mese == mese, ct);
            var stato = p?.Stato ?? StatoPeriodo.Aperto;
            var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
            var mesi = db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al);
            var kpi = await mesi.GroupBy(_ => 1).Select(x => new KpiMeseDto(x.Count(), x.Sum(i => i.MinutiTotali),
                    x.Select(i => i.ClienteId).Distinct().Count(), x.Select(i => i.DipendenteId).Distinct().Count(),
                    x.Sum(i => i.ImportoTotale)))
                .FirstOrDefaultAsync(ct) ?? new KpiMeseDto(0, 0, 0, 0, 0);
            var salvati = await db.ReportClientiMese.AsNoTracking().Where(r => r.PeriodoMensileId == (p == null ? 0 : p.Id))
                .Select(r => new { r.StatoFatturazione, r.Imponibile }).ToListAsync(ct);
            if (stato == StatoPeriodo.Chiuso) kpi = kpi with { Imponibile = salvati.Sum(r => r.Imponibile) };
            // In un mese chiuso non c'è più nulla da correggere: le anomalie non si calcolano.
            var anomalie = stato == StatoPeriodo.Chiuso ? [] : await verifica.AnomalieAsync(anno, mese, p?.AnomalieIgnorate ?? [], ct);
            return Results.Ok(new PeriodoDto(anno, mese, stato, p?.ChiusoIl,
                (p?.Registro ?? []).OrderBy(r => r.CreatoIl).ThenBy(r => r.Id).Select(r => new RegistroPeriodoDto(r.DaStato, r.AStato,
                    r.Motivo, $"{r.Dipendente!.Nome} {r.Dipendente.Cognome}", r.CreatoIl)).ToList(),
                kpi, anomalie, p?.AnomalieIgnorate.Count ?? 0,
                salvati.Count(r => r.StatoFatturazione == StatoFatturazione.Fatturato),
                stato == StatoPeriodo.Chiuso ? salvati.Count(r => r.StatoFatturazione == StatoFatturazione.DaFatturare) : 0));
        });

        g.MapPost("/{anno:int}/{mese:int}/avvia-verifica", (int anno, int mese, [AsParameters] Servizi s, CancellationToken ct) =>
            TransizioneAsync(anno, mese, StatoPeriodo.Aperto, StatoPeriodo.InVerifica, null, s, ct));

        g.MapPost("/{anno:int}/{mese:int}/riapri-modifiche", (int anno, int mese, [AsParameters] Servizi s, CancellationToken ct) =>
            TransizioneAsync(anno, mese, StatoPeriodo.InVerifica, StatoPeriodo.Aperto, null, s, ct));

        g.MapPost("/{anno:int}/{mese:int}/riapri", (int anno, int mese, RiapriRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
            TransizioneAsync(anno, mese, StatoPeriodo.Chiuso, StatoPeriodo.InVerifica, req.Motivo!.Trim(), s, ct))
            .Valida<RiapriRequest>();

        g.MapPost("/{anno:int}/{mese:int}/chiudi", async (int anno, int mese, ChiudiRequest? req, [AsParameters] Servizi s,
            VerificaMeseService verifica, ReportClienteBuilder report, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var p = await BloccaAsync(s, anno, mese, ct);
            if (p.Stato != StatoPeriodo.InVerifica) return Esiti.Conflitto(MotivoTransizioneNonAmmessa(p.Stato, StatoPeriodo.Chiuso));

            var anomalie = await verifica.AnomalieAsync(anno, mese, p.AnomalieIgnorate, ct);
            var bloccanti = anomalie.Where(a => a.Bloccante).ToList();
            if (bloccanti.Count > 0)
                return ConflittoAnomalie(string.Join(" · ", bloccanti.Select(a => a.Descrizione)), bloccanti);
            if (anomalie.Count > 0 && req?.ConfermaAnomalie != true) return ConflittoAnomalie(AnomalieDaConfermare, anomalie);

            await SalvaTotaliAsync(s.Db, report, p, ct);
            p.Stato = StatoPeriodo.Chiuso;
            p.ChiusoIl = s.Clock.GetUtcNow();
            p.ChiusoDaId = s.Ctx.DipendenteId;
            Registra(p, StatoPeriodo.InVerifica, StatoPeriodo.Chiuso, null, s);
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            s.Periodi.Invalida();
            return Results.Ok(new StatoMeseDto(anno, mese, p.Stato, false));
        });

        g.MapPost("/{anno:int}/{mese:int}/anomalie/{chiave}/ignora", async (int anno, int mese, string chiave,
            [AsParameters] Servizi s, VerificaMeseService verifica, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var p = await BloccaAsync(s, anno, mese, ct);
            if (p.Stato == StatoPeriodo.Chiuso) return Esiti.Conflitto(RegolePeriodo.Chiuso);
            var anomalia = (await verifica.AnomalieAsync(anno, mese, p.AnomalieIgnorate, ct)).FirstOrDefault(a => a.Chiave == chiave);
            if (anomalia is null) return Results.NotFound();
            if (anomalia.Bloccante) return Esiti.Conflitto("Questa anomalia non si può ignorare: va risolta");
            p.AnomalieIgnorate = [.. p.AnomalieIgnorate, chiave];
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        });

        g.MapPost("/{anno:int}/{mese:int}/ricalcola", async (int anno, int mese, bool? simula, [AsParameters] Servizi s,
            VerificaMeseService verifica, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            if (simula == true)
            {
                if (await s.Periodi.StatoDiAsync(new DateOnly(anno, mese, 1), ct) == StatoPeriodo.Chiuso)
                    return Esiti.Conflitto(RegolePeriodo.Chiuso);
                return Results.Ok(await verifica.RicalcoloAsync(anno, mese, false, s.Ctx.DipendenteId, ct));
            }
            // Il lock sul periodo impedisce che il mese venga chiuso mentre gli importi cambiano.
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var p = await BloccaAsync(s, anno, mese, ct);
            if (p.Stato == StatoPeriodo.Chiuso) return Esiti.Conflitto(RegolePeriodo.Chiuso);
            var esito = await verifica.RicalcoloAsync(anno, mese, true, s.Ctx.DipendenteId, ct);
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(esito);
        });

        g.MapGet("/{anno:int}/{mese:int}/clienti", async (int anno, int mese, ReportClienteBuilder report, CancellationToken ct) =>
            MeseNonValido(anno, mese) ?? Results.Ok(await report.RiepilogoAsync(anno, mese, ct)));

        g.MapGet("/{anno:int}/{mese:int}/clienti/{clienteId:int}", async (int anno, int mese, int clienteId,
            ReportClienteBuilder report, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            return await report.ClienteAsync(anno, mese, clienteId, ct) is { } r ? Results.Ok(r) : Results.NotFound();
        });

        g.MapGet("/{anno:int}/{mese:int}/clienti/{clienteId:int}/pdf", async (int anno, int mese, int clienteId, string? formato,
            bool? nascondiTariffe, ReportClienteBuilder report, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            if (!Enum.TryParse<FormatoPdf>(formato ?? nameof(FormatoPdf.Dettagliato), true, out var f) || !Enum.IsDefined(f))
                return Esiti.Campo("formato", "Formato non valido: dettagliato o sintetico");
            if (await report.ClienteAsync(anno, mese, clienteId, ct) is not { } r) return Results.NotFound();
            return Results.File(ReportPdf.Genera(r, f, nascondiTariffe == true), "application/pdf",
                NomiFile.Pdf(anno, mese, r.Cliente.Nome));
        });

        g.MapGet("/{anno:int}/{mese:int}/excel", async (int anno, int mese, ReportClienteBuilder report, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            return Results.File(ReportExcel.Genera(anno, mese, await report.MeseAsync(anno, mese, ct)),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", NomiFile.Excel(anno, mese));
        });

        // Canone del mese modificabile finché il mese non è chiuso (ratei, sconti); importo null → torna a quello del contratto.
        g.MapPut("/{anno:int}/{mese:int}/clienti/{clienteId:int}/canone", async (int anno, int mese, int clienteId,
            CanoneMeseRequest req, [AsParameters] Servizi s, ReportClienteBuilder report, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            if (!await s.Db.Clienti.AnyAsync(c => c.Id == clienteId, ct)) return Results.NotFound();
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var p = await BloccaAsync(s, anno, mese, ct);
            if (p.Stato == StatoPeriodo.Chiuso) return Esiti.Conflitto(RegolePeriodo.Chiuso);
            var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
            var contratto = await s.Db.ContrattiCanone.AsNoTracking()
                .Where(c => c.ClienteId == clienteId && c.Dal <= al && (c.Al == null || c.Al >= dal)).FirstOrDefaultAsync(ct);
            if (contratto is null) return Esiti.Conflitto("Il cliente non ha un canone attivo in questo mese");

            var r = await s.Db.ReportClientiMese.FirstOrDefaultAsync(x => x.PeriodoMensileId == p.Id && x.ClienteId == clienteId, ct);
            if (r is null)
                s.Db.ReportClientiMese.Add(r = new ReportClienteMese { PeriodoMensileId = p.Id, ClienteId = clienteId });
            r.ContrattoCanoneId = contratto.Id;
            r.CanoneModificato = req.Importo is not null;
            r.ImportoCanone = req.Importo ?? contratto.ImportoMensile;
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(await report.ClienteAsync(anno, mese, clienteId, ct));
        }).Valida<CanoneMeseRequest>();

        g.MapPut("/{anno:int}/{mese:int}/clienti/{clienteId:int}/fatturazione", async (int anno, int mese, int clienteId,
            FatturazioneRequest req, [AsParameters] Servizi s, ReportClienteBuilder report, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            if (await s.Periodi.StatoDiAsync(new DateOnly(anno, mese, 1), ct) != StatoPeriodo.Chiuso)
                return Esiti.Conflitto(ChiudiPrimaIlMese);
            var r = await s.Db.ReportClientiMese
                .FirstOrDefaultAsync(x => x.PeriodoMensile!.Anno == anno && x.PeriodoMensile.Mese == mese && x.ClienteId == clienteId, ct);
            if (r is null) return Results.NotFound();
            r.StatoFatturazione = req.Stato;
            r.NoteFatturazione = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
            if (req.Stato == StatoFatturazione.Fatturato)
            {
                // Il totale fatturato si fissa quando il cliente diventa Fatturato; correggere numero o data non lo cambia.
                if (r.TotaleFatturato is null || r.NumeroFattura is null) r.TotaleFatturato = r.Totale;
                r.NumeroFattura = req.NumeroFattura!.Trim();
                r.DataFattura = req.DataFattura;
            }
            else
            {
                r.NumeroFattura = null;
                r.DataFattura = null;
                r.TotaleFatturato = null;
            }
            await s.Db.SaveChangesAsync(ct);
            return Results.Ok((await report.RiepilogoAsync(anno, mese, ct)).Clienti.Single(c => c.ClienteId == clienteId));
        }).Valida<FatturazioneRequest>();
    }

    /// <summary>Dipendenze comuni delle operazioni che cambiano il periodo.</summary>
    public sealed record Servizi(RapportiniDbContext Db, ContestoRichiesta Ctx, IStatoPeriodo Periodi, TimeProvider Clock);

    private static IResult? MeseNonValido(int anno, int mese)
        => mese is < 1 or > 12 || anno is < 2000 or > 2100 ? Esiti.Campo("mese", "Mese non valido") : null;

    private static IResult ConflittoAnomalie(string titolo, List<AnomaliaDto> anomalie) => Results.Problem(statusCode: 409,
        title: titolo, type: "conflitto", extensions: new Dictionary<string, object?> { ["anomalie"] = anomalie });

    private static string MotivoTransizioneNonAmmessa(StatoPeriodo da, StatoPeriodo a) => (da, a) switch
    {
        (StatoPeriodo.Aperto, StatoPeriodo.Chiuso) => AvviaPrimaLaVerifica,
        (StatoPeriodo.Chiuso, _) => "Il mese è chiuso",
        (StatoPeriodo.InVerifica, StatoPeriodo.InVerifica) => "Il mese è già in verifica",
        (StatoPeriodo.Aperto, _) => "Il mese è già aperto",
        _ => "Il mese è in verifica",
    };

    private static async Task<IResult> TransizioneAsync(int anno, int mese, StatoPeriodo da, StatoPeriodo a, string? motivo,
        Servizi s, CancellationToken ct)
    {
        if (MeseNonValido(anno, mese) is { } errore) return errore;
        await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
        var p = await BloccaAsync(s, anno, mese, ct);
        if (p.Stato != da) return Esiti.Conflitto(MotivoTransizioneNonAmmessa(p.Stato, a));
        p.Stato = a;
        if (a != StatoPeriodo.Chiuso) { p.ChiusoIl = null; p.ChiusoDaId = null; }
        Registra(p, da, a, motivo, s);
        await s.Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        s.Periodi.Invalida();
        return Results.Ok(new StatoMeseDto(anno, mese, a, true));
    }

    private static void Registra(PeriodoMensile p, StatoPeriodo da, StatoPeriodo a, string? motivo, Servizi s)
        => s.Db.RegistriPeriodi.Add(new RegistroPeriodo
        {
            PeriodoMensileId = p.Id, DaStato = da, AStato = a, Motivo = motivo, DipendenteId = s.Ctx.DipendenteId,
            CreatoIl = s.Clock.GetUtcNow(),
        });

    /// <summary>
    /// Crea il periodo se manca (Aperto) e lo blocca con SELECT … FOR UPDATE fino alla fine della transazione: transizioni,
    /// ricalcolo e chiusura dello stesso mese non si sovrappongono.
    /// </summary>
    private static async Task<PeriodoMensile> BloccaAsync(Servizi s, int anno, int mese, CancellationToken ct)
    {
        var azienda = s.Ctx.AziendaId;
        var ora = s.Clock.GetUtcNow();
        await s.Db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PeriodiMensili" ("AziendaId", "Anno", "Mese", "Stato", "CreatoIl", "ModificatoIl")
            VALUES ({azienda}, {(short)anno}, {(short)mese}, {(short)StatoPeriodo.Aperto}, {ora}, {ora})
            ON CONFLICT ("AziendaId", "Anno", "Mese") DO NOTHING
            """, ct);
        var righe = await s.Db.PeriodiMensili.FromSqlInterpolated($"""
            SELECT * FROM "PeriodiMensili" WHERE "AziendaId" = {azienda} AND "Anno" = {(short)anno} AND "Mese" = {(short)mese} FOR UPDATE
            """).IgnoreQueryFilters().AsTracking().ToListAsync(ct);
        return righe.Single();
    }

    /// <summary>
    /// Totali per cliente alla chiusura (upsert), con canone ed extra dei clienti a canone. Stato e dati di fatturazione
    /// restano; un cliente senza più interventi né canone perde la riga, salvo se già Fatturato: allora resta a zero e
    /// l'avviso "totale cambiato" lo segnala.
    /// </summary>
    private static async Task SalvaTotaliAsync(RapportiniDbContext db, ReportClienteBuilder builder, PeriodoMensile p, CancellationToken ct)
    {
        var aliquota = await db.Aziende.Where(a => a.Id == p.AziendaId).Select(a => a.AliquotaIva).FirstAsync(ct);
        var totali = (await builder.MeseAsync(p.Anno, p.Mese, ct)).Where(r => r.Indirizzi.Count > 0 || r.Canone is not null)
            .ToDictionary(r => r.Cliente.Id);
        var esistenti = await db.ReportClientiMese.Where(r => r.PeriodoMensileId == p.Id).ToDictionaryAsync(r => r.ClienteId, ct);

        foreach (var r in esistenti.Values.Where(r => !totali.ContainsKey(r.ClienteId)))
        {
            if (r.StatoFatturazione != StatoFatturazione.Fatturato) { db.ReportClientiMese.Remove(r); continue; }
            r.Minuti = 0;
            r.ImportoManodopera = r.ImportoAttrezzature = r.ImportoTrasferta = r.Imponibile = r.Iva = r.Totale = 0;
            r.ContrattoCanoneId = null;
            r.ImportoCanone = r.ImportoExtra = 0;
            r.ValoreConsuntivoCompreso = null;
            r.CanoneModificato = false;
            r.AliquotaIva = aliquota;
        }
        foreach (var (clienteId, t) in totali)
        {
            if (!esistenti.TryGetValue(clienteId, out var r))
                db.ReportClientiMese.Add(r = new ReportClienteMese { PeriodoMensileId = p.Id, ClienteId = clienteId });
            r.Minuti = t.Minuti;
            r.ImportoManodopera = t.Manodopera;
            r.ImportoAttrezzature = t.Attrezzature;
            r.ImportoTrasferta = t.Trasferte;
            r.ContrattoCanoneId = t.Canone?.ContrattoId;
            r.ImportoCanone = t.Canone?.Importo ?? 0;
            r.ImportoExtra = t.Canone?.Extra ?? 0;
            r.ValoreConsuntivoCompreso = t.Canone?.ValoreConsuntivoCompreso;
            r.CanoneModificato = t.Canone?.Modificato ?? false;
            r.Imponibile = t.Imponibile;
            r.AliquotaIva = aliquota;
            r.Iva = ReportClienteMese.CalcolaIva(t.Imponibile, aliquota);
            r.Totale = r.Imponibile + r.Iva;
        }
    }
}
