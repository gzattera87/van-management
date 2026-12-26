using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record QuotaIvaDto(decimal Percentuale, string? Natura, decimal Imponibile);

public record RataFatturazioneDto(int Id, string Descrizione, decimal Importo, DateOnly? DataPrevista);

/// <param name="Residuo">Imponibile ancora da fatturare, IVA esclusa.</param>
public record FatturazioneCommessaDto(decimal Imponibile, decimal Iva, decimal Totale, decimal Fatturato, decimal Residuo,
    IReadOnlyList<QuotaIvaDto> ResiduoPerAliquota, IReadOnlyList<RataFatturazioneDto> Rate,
    IReadOnlyList<FatturaElencoDto> Fatture, bool PuoiFatturare, string? Motivo);

/// <summary>Acconto e saldo a partire da una commessa: /gestione/commesse/{id}/fatture/...</summary>
public static class FattureCommessaEndpoints
{
    public static void MapFatturazioneCommessa(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/fatturazione", FatturazioneAsync);
        g.MapPost("/{id:int}/fatture/acconto", AccontoAsync).Valida<AccontoFatturaRequest>();
        g.MapPost("/{id:int}/fatture/saldo", SaldoAsync);
        g.MapPost("/{id:int}/fatture/consuntivo", ConsuntivoAsync).Valida<FatturaConsuntivoRequest>();
    }

    /// <summary>Bozza per un Intervento senza preventivo, da ciò che si è fatto: le righe si modificano.</summary>
    private static async Task<IResult> ConsuntivoAsync(int id, FatturaConsuntivoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.Stato == StatoCommessa.Annullata) return Esiti.Conflitto("La commessa è annullata");
        if (x.PreventivoId is not null)
            return Results.Problem(statusCode: 409, type: "usa-saldo",
                title: "La commessa ha un preventivo: si fattura con gli acconti e il saldo");

        var caricatore = new CaricatoreConsuntivo(db);
        var d = (await caricatore.CaricaAsync([x], false, ct))[id];
        if (d.Fatturato > 0) return Esiti.Conflitto("L'intervento è già stato fatturato");

        var ore = await db.RegistrazioniOre.AsNoTracking().Where(r => r.CommessaId == id).ToListAsync(ct);
        var movimenti = await db.MovimentiMagazzino.AsNoTracking().Where(m => m.CommessaId == id).ToListAsync(ct);
        var esterni = await db.CostiCommessa.AsNoTracking().Where(c => c.CommessaId == id).OrderBy(c => c.Data)
            .ThenBy(c => c.Id).ToListAsync(ct);
        var proposta = caricatore.Proposta(CaricatoreConsuntivo.Cose(ore, movimenti, esterni), req.RicaricoEsterni,
            x.ListinoId);
        if (proposta.Righe.Count == 0)
            return Esiti.Conflitto("Non ci sono ore, materiali prelevati né costi esterni da fatturare");
        if (proposta.RigheSenzaAliquota > 0) return Esiti.Conflitto("Manca l'aliquota IVA predefinita");

        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var f = await NuovaFatturaAsync(db, x, TipoFattura.Fattura, oggi, $"Intervento: {x.Titolo}", ct);
        f.Righe.AddRange(proposta.Righe);
        FattureEndpoints.Ricalcola(f);
        f.Firma(ctx, true);
        db.Fatture.Add(f);
        if (await db.SalvaOConflittoAsync(FattureEndpoints.Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Created($"/fatture/{f.Id}", await FattureEndpoints.SchedaAsync(db, f.Id, ct));
    }

    private sealed record Lavori(List<RigaFattura> Righe, List<QuotaIva> Lordo, List<QuotaIva> Imponibile);

    /// <summary>Righe del preventivo accettato e delle varianti accettate, con lordo e imponibile per aliquota.</summary>
    private static async Task<Lavori> LavoriAsync(AllestimentiDbContext db, Commessa x, CancellationToken ct)
    {
        var preventivi = await db.Preventivi.AsNoTracking().Include(p => p.Sezioni).ThenInclude(s => s.Righe).AsSplitQuery()
            .Where(p => (p.Id == x.PreventivoId || p.CommessaId == x.Id) && p.Stato == StatoPreventivo.Accettato)
            .OrderBy(p => p.CommessaId == null ? 0 : 1).ThenBy(p => p.Anno).ThenBy(p => p.Numero).ThenBy(p => p.Revisione)
            .ToListAsync(ct);
        var riferimenti = await db.AliquoteIva.AsNoTracking().ToDictionaryAsync(a => a.Id, a => a.RiferimentoNormativo, ct);

        var righe = new List<RigaFattura>();
        var lordo = new List<QuotaIva>();
        var imponibile = new List<QuotaIva>();
        foreach (var p in preventivi)
        {
            var sezioni = p.Sezioni.OrderBy(s => s.Ordine).ToList();
            var totali = CalcolatorePreventivo.Calcola([.. sezioni.Select(s => new SezioneDaCalcolare(s.Facoltativa, s.Selezionata,
                [.. s.Righe.OrderBy(r => r.Ordine).Select(r => new RigaDaCalcolare(r.Quantita, r.PrezzoUnitario, r.ScontoPercento,
                    r.PercentualeIva, r.NaturaIva, r.CostoUnitario, r.Tipo == TipoRiga.Nota))]))], p.ScontoPercento);
            lordo.AddRange(totali.Riepilogo.Select(r => new QuotaIva(r.Percentuale, r.Natura, r.Lordo)));
            imponibile.AddRange(totali.Riepilogo.Select(r => new QuotaIva(r.Percentuale, r.Natura, r.Imponibile)));

            var prima = righe.Count;
            foreach (var s in sezioni.Where(s => !s.Facoltativa || s.Selezionata))
                foreach (var r in s.Righe.Where(r => r.Tipo != TipoRiga.Nota).OrderBy(r => r.Ordine))
                    righe.Add(new RigaFattura
                    {
                        Tipo = TipoRigaFattura.Normale, ArticoloId = r.ArticoloId, Descrizione = r.Descrizione,
                        UnitaMisura = r.UnitaMisura, Quantita = r.Quantita,
                        PrezzoUnitario = r.PrezzoUnitario, ScontoPercento = r.ScontoPercento, AliquotaIvaId = r.AliquotaIvaId,
                        PercentualeIva = r.PercentualeIva, NaturaIva = r.NaturaIva,
                        RiferimentoNormativo = r.AliquotaIvaId is { } a ? riferimenti.GetValueOrDefault(a) : null, Importo = r.Importo,
                    });
            if (p.CommessaId is not null && righe.Count > prima)
            {
                var primaRiga = righe[prima];
                righe.Insert(prima, new RigaFattura
                {
                    Tipo = TipoRigaFattura.Descrittiva, Descrizione = $"Variante: {p.Oggetto}", AliquotaIvaId = primaRiga.AliquotaIvaId,
                    PercentualeIva = primaRiga.PercentualeIva, NaturaIva = primaRiga.NaturaIva,
                });
            }
        }
        return new Lavori(righe, lordo, imponibile);
    }

    /// <summary>Fatturato netto per aliquota: fatture e acconti (anche in bozza) meno le note di credito emesse.</summary>
    private static (List<Fattura> Fatture, List<QuotaIva> Fatturato) Fatturato(IReadOnlyList<Fattura> tutte)
    {
        var effettive = tutte.Where(f => f.Tipo != TipoFattura.NotaCredito).ToList();
        var stornate = tutte.Where(f => f.Tipo == TipoFattura.NotaCredito && f.Numero is not null)
            .SelectMany(f => FattureEndpoints.Quote(f).Select(q => q with { Imponibile = -q.Imponibile }));
        return (effettive, [.. CalcolatoreFattura.Somma(effettive.SelectMany(FattureEndpoints.Quote).Concat(stornate))]);
    }

    private static async Task<List<Fattura>> FattureCommessaAsync(AllestimentiDbContext db, int commessaId, CancellationToken ct)
        => await db.Fatture.AsNoTracking().Include(f => f.Righe).AsSplitQuery().Where(f => f.CommessaId == commessaId).ToListAsync(ct);

    private static string? MotivoNonFatturabile(Commessa x)
        => x.Stato == StatoCommessa.Annullata ? "La commessa è annullata"
            : x.PreventivoId is null ? "La commessa non ha un preventivo accettato: usa la fattura a consuntivo"
            : null;

    private static async Task<IResult> FatturazioneAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        var lavori = await LavoriAsync(db, x, ct);
        var commessa = CalcolatoreFattura.Somma(lavori.Imponibile);
        var tutte = await FattureCommessaAsync(db, id, ct);
        var (_, fatturato) = Fatturato(tutte);
        var residuo = CalcolatoreFattura.Residuo(commessa, fatturato);
        var iva = commessa.Sum(q => CalcolatoreFattura.Arrotonda(q.Imponibile * q.Percentuale / 100));
        var rate = await db.RateCommessa.AsNoTracking().Where(r => r.CommessaId == id).OrderBy(r => r.Ordine)
            .Select(r => new RataFatturazioneDto(r.Id, r.Descrizione, r.Importo, r.DataPrevista)).ToListAsync(ct);
        var elenco = await db.Fatture.AsNoTracking().Where(f => f.CommessaId == id).OrderBy(f => f.Data).ThenBy(f => f.Id)
            .Select(f => new FatturaElencoDto(f.Id, f.Tipo, f.Stato, f.Anno, f.Numero, f.NumeroStampato, f.Data, f.SoggettoId, "",
                f.CommessaId, f.Imponibile, f.Iva, f.Totale)).ToListAsync(ct);
        var motivo = MotivoNonFatturabile(x);
        return Results.Ok(new FatturazioneCommessaDto(commessa.Sum(q => q.Imponibile), iva, commessa.Sum(q => q.Imponibile) + iva,
            fatturato.Sum(q => q.Imponibile), residuo.Sum(q => q.Imponibile),
            [.. residuo.Select(q => new QuotaIvaDto(q.Percentuale, q.Natura, q.Imponibile))], rate, elenco, motivo is null, motivo));
    }

    private static async Task<Fattura> NuovaFatturaAsync(AllestimentiDbContext db, Commessa x, TipoFattura tipo, DateOnly oggi,
        string causale, CancellationToken ct)
    {
        var f = new Fattura
        {
            Tipo = tipo, SoggettoId = x.SoggettoId, CommessaId = x.Id, Data = oggi, Anno = (short)oggi.Year,
            Causale = causale.Length > 200 ? causale[..200] : causale, ListinoId = x.ListinoId,
        };
        // L'accordo del preventivo accettato vale più di quello, magari cambiato, del cliente.
        var (condizione, modalita) = await PagamentoProposto.VenditaAsync(db, x.SoggettoId, x.PreventivoId, ct);
        PagamentoProposto.Imposta(f, condizione);
        PagamentoProposto.Imposta(f, modalita);
        return f;
    }

    private static async Task<IResult> AccontoAsync(int id, AccontoFatturaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        if (MotivoNonFatturabile(x) is { } motivo) return Esiti.Conflitto(motivo);

        string descrizione = "Acconto";
        decimal importo;
        if (req.RataId is { } rid)
        {
            if (await db.RateCommessa.AsNoTracking().FirstOrDefaultAsync(r => r.Id == rid && r.CommessaId == id, ct) is not { } rata)
                return Esiti.Campo("rataId", "Rata non trovata");
            importo = rata.Importo;
            descrizione = rata.Descrizione;
        }
        else importo = req.Importo!.Value;

        var lavori = await LavoriAsync(db, x, ct);
        var commessa = CalcolatoreFattura.Somma(lavori.Imponibile);
        var (_, fatturato) = Fatturato(await FattureCommessaAsync(db, id, ct));
        var residuo = CalcolatoreFattura.Residuo(commessa, fatturato).Sum(q => q.Imponibile);
        if (importo > residuo)
            return Esiti.Conflitto($"L'acconto supera quanto resta da fatturare: residuo {residuo:0.00} € (IVA esclusa)");

        var quote = CalcolatoreFattura.RipartisciAcconto(commessa, importo);
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var f = await NuovaFatturaAsync(db, x, TipoFattura.Acconto, oggi, $"Acconto: {x.Titolo}", ct);
        var aliquote = lavori.Righe.Where(r => r.Tipo == TipoRigaFattura.Normale).GroupBy(r => (r.PercentualeIva, r.NaturaIva))
            .ToDictionary(g => g.Key, g => g.First());
        short ordine = 0;
        foreach (var q in quote)
        {
            var modello = aliquote[(q.Percentuale, q.Natura)];
            f.Righe.Add(new RigaFattura
            {
                Tipo = TipoRigaFattura.Normale, Descrizione = $"{descrizione} - {x.Titolo}", Quantita = 1, PrezzoUnitario = q.Imponibile,
                Importo = q.Imponibile, AliquotaIvaId = modello.AliquotaIvaId, PercentualeIva = q.Percentuale, NaturaIva = q.Natura,
                RiferimentoNormativo = modello.RiferimentoNormativo, Ordine = ordine++,
            });
        }

        FattureEndpoints.Ricalcola(f);
        f.Firma(ctx, true);
        db.Fatture.Add(f);
        if (await db.SalvaOConflittoAsync(FattureEndpoints.Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Created($"/fatture/{f.Id}", await FattureEndpoints.SchedaAsync(db, f.Id, ct));
    }

    private static async Task<IResult> SaldoAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx, IAziendaCorrente azienda,
        TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        if (MotivoNonFatturabile(x) is { } motivo) return Esiti.Conflitto(motivo);

        var tutte = await FattureCommessaAsync(db, id, ct);
        var effettive = tutte.Where(f => f.Tipo != TipoFattura.NotaCredito).ToList();
        var note = tutte.Where(f => f.Tipo == TipoFattura.NotaCredito && f.Numero is not null).ToList();
        // Una nota di credito riduce solo la fattura che storna.
        decimal Netto(Fattura f) => FattureEndpoints.Quote(f).Sum(q => q.Imponibile)
            - note.Where(n => n.FatturaOrigineId == f.Id).Sum(n => FattureEndpoints.Quote(n).Sum(q => q.Imponibile));
        if (effettive.Any(f => f.Tipo == TipoFattura.Fattura && Netto(f) > 0)) return Esiti.Conflitto("La commessa è già stata saldata");
        if (effettive.Any(f => f.Tipo == TipoFattura.Acconto && f.Stato == StatoFattura.Bozza))
            return Esiti.Conflitto("C'è un acconto in bozza: emettilo o eliminalo prima del saldo");

        var lavori = await LavoriAsync(db, x, ct);
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var f = await NuovaFatturaAsync(db, x, TipoFattura.Fattura, oggi, $"Saldo: {x.Titolo}", ct);
        short ordine = 0;
        foreach (var r in lavori.Righe)
        {
            r.Ordine = ordine++;
            f.Righe.Add(r);
        }
        var modelli = lavori.Righe.Where(r => r.Tipo == TipoRigaFattura.Normale).GroupBy(r => (r.PercentualeIva, r.NaturaIva))
            .ToDictionary(g => g.Key, g => g.First());
        foreach (var sconto in CalcolatoreFattura.Sconto(lavori.Lordo, lavori.Imponibile))
        {
            var m = modelli[(sconto.Percentuale, sconto.Natura)];
            f.Righe.Add(new RigaFattura
            {
                Tipo = TipoRigaFattura.Sconto, Descrizione = "Sconto", Quantita = 1, PrezzoUnitario = sconto.Imponibile,
                Importo = sconto.Imponibile, AliquotaIvaId = m.AliquotaIvaId, PercentualeIva = sconto.Percentuale,
                NaturaIva = sconto.Natura, RiferimentoNormativo = m.RiferimentoNormativo, Ordine = ordine++,
            });
        }
        // Acconti emessi e non stornati: si scomputa quel che resta di ciascuno, per aliquota.
        foreach (var acconto in effettive.Where(a => a.Tipo == TipoFattura.Acconto).OrderBy(a => a.Data).ThenBy(a => a.Numero))
        {
            var residui = CalcolatoreFattura.Residuo(CalcolatoreFattura.Somma(FattureEndpoints.Quote(acconto)),
                note.Where(n => n.FatturaOrigineId == acconto.Id).SelectMany(FattureEndpoints.Quote));
            foreach (var q in residui.Where(q => q.Imponibile != 0))
            {
                var riga = acconto.Righe.First(r => r.PercentualeIva == q.Percentuale && r.NaturaIva == q.Natura);
                f.Righe.Add(new RigaFattura
                {
                    Tipo = TipoRigaFattura.StornoAcconto, FatturaAccontoId = acconto.Id,
                    Descrizione = $"Acconto fattura {acconto.NumeroStampato} del {acconto.Data:dd/MM/yyyy}", Quantita = 1,
                    PrezzoUnitario = -q.Imponibile, Importo = -q.Imponibile, AliquotaIvaId = riga.AliquotaIvaId,
                    PercentualeIva = q.Percentuale, NaturaIva = q.Natura, RiferimentoNormativo = riga.RiferimentoNormativo,
                    Ordine = ordine++,
                });
            }
        }
        FattureEndpoints.Ricalcola(f);
        if (f.Totale <= 0) return Esiti.Conflitto("Non resta nulla da fatturare");
        f.Firma(ctx, true);
        db.Fatture.Add(f);
        if (await db.SalvaOConflittoAsync(FattureEndpoints.Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Created($"/fatture/{f.Id}", await FattureEndpoints.SchedaAsync(db, f.Id, ct));
    }
}
