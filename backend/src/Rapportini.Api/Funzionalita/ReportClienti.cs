using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Modello del report (unico per JSON, PDF ed Excel) ---

public record DatiAziendaReport(string RagioneSociale, string? PartitaIva, string? Sede);
public record DatiClienteReport(int Id, string Nome, TipoCliente Tipo, string? PartitaIva, string? CodiceFiscale,
    string? CodiceSdi, string? Pec, string? Email);
public record RigaReport(string Attivita, string? Descrizione, int Minuti, decimal Tariffa, decimal Importo);
public record UtilizzoReport(string Attrezzatura, decimal Quantita, string Unita, decimal Costo, decimal Importo);
public record TrasfertaReport(string Mezzo, decimal? Km, decimal? CostoKm, decimal Importo);
public record InterventoReport(int Id, DateOnly Data, int DipendenteId, string Dipendente, List<RigaReport> Attivita,
    List<UtilizzoReport> Attrezzature, TrasfertaReport? Trasferta, int Minuti, decimal Totale);
public record SezioneIndirizzoReport(int IndirizzoId, string? Etichetta, string Indirizzo, List<InterventoReport> Interventi,
    int Minuti, decimal Subtotale);
public record RiepilogoVoceReport(string Voce, int Minuti, decimal Importo);
public record FatturazioneDto(StatoFatturazione Stato, string? NumeroFattura, DateOnly? DataFattura, decimal? TotaleFatturato,
    string? Note, bool TotaleCambiato);

public record ReportCliente(DatiAziendaReport Azienda, DatiClienteReport Cliente, int Anno, int Mese, StatoPeriodo StatoPeriodo,
    bool Provvisorio, List<SezioneIndirizzoReport> Indirizzi, List<RiepilogoVoceReport> PerAttivita,
    List<RiepilogoVoceReport> PerDipendente, int Minuti, decimal Manodopera, decimal Attrezzature, decimal Trasferte,
    decimal Imponibile, decimal AliquotaIva, decimal Iva, decimal Totale, FatturazioneDto Fatturazione);

/// <summary>Riga del riepilogo per cliente del mese.</summary>
public record RiepilogoClienteDto(int ClienteId, string Nome, int Minuti, decimal Manodopera, decimal Attrezzature,
    decimal Trasferte, decimal Imponibile, decimal Iva, decimal Totale, FatturazioneDto Fatturazione);
public record RiepilogoClientiDto(int Anno, int Mese, StatoPeriodo Stato, List<RiepilogoClienteDto> Clienti, int Minuti,
    decimal Imponibile, decimal Iva, decimal Totale);

/// <summary>
/// Costruisce il report dei clienti di un mese dall'azienda corrente: dettaglio dagli interventi, IVA sull'imponibile del
/// cliente con l'aliquota delle impostazioni (mesi aperti) o quella salvata alla chiusura (mesi chiusi).
/// </summary>
public sealed class ReportClienteBuilder(RapportiniDbContext db, IAziendaCorrente azienda, IStatoPeriodo periodi)
{
    /// <summary>Report di un cliente; null se il cliente non esiste nell'azienda o non ha nulla nel mese.</summary>
    public async Task<ReportCliente?> ClienteAsync(int anno, int mese, int clienteId, CancellationToken ct)
        => (await CostruisciAsync(anno, mese, clienteId, ct)).SingleOrDefault();

    /// <summary>Report di tutti i clienti del mese, per imponibile decrescente.</summary>
    public Task<List<ReportCliente>> MeseAsync(int anno, int mese, CancellationToken ct) => CostruisciAsync(anno, mese, null, ct);

    /// <summary>
    /// Riepilogo per cliente: per i mesi chiusi i totali salvati alla chiusura, altrimenti calcolati dagli interventi.
    /// </summary>
    public async Task<RiepilogoClientiDto> RiepilogoAsync(int anno, int mese, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var stato = await periodi.StatoDiAsync(dal, ct);
        var salvati = await Salvati(anno, mese).Include(r => r.Cliente).ToListAsync(ct);
        List<RiepilogoClienteDto> clienti;
        if (stato == StatoPeriodo.Chiuso)
            clienti = salvati.Select(r => new RiepilogoClienteDto(r.ClienteId, r.Cliente!.Nome, r.Minuti, r.ImportoManodopera,
                r.ImportoAttrezzature, r.ImportoTrasferta, r.Imponibile, r.Iva, r.Totale, Fatturazione(r, r.Totale))).ToList();
        else
        {
            var aliquota = await AliquotaAziendaAsync(ct);
            var perCliente = salvati.ToDictionary(r => r.ClienteId);
            var totali = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
                .GroupBy(i => new { i.ClienteId, i.Cliente!.Nome })
                .Select(g => new
                {
                    g.Key.ClienteId, g.Key.Nome, Minuti = g.Sum(i => i.MinutiTotali), M = g.Sum(i => i.ImportoManodopera),
                    A = g.Sum(i => i.ImportoAttrezzature), T = g.Sum(i => i.ImportoTrasferta), Imp = g.Sum(i => i.ImportoTotale),
                })
                .ToListAsync(ct);
            clienti = totali.Select(t =>
            {
                var iva = ReportClienteMese.CalcolaIva(t.Imp, aliquota);
                return new RiepilogoClienteDto(t.ClienteId, t.Nome, t.Minuti, t.M, t.A, t.T, t.Imp, iva, t.Imp + iva,
                    Fatturazione(perCliente.GetValueOrDefault(t.ClienteId), t.Imp + iva));
            }).ToList();
        }
        clienti = clienti.OrderByDescending(c => c.Imponibile).ThenBy(c => c.Nome).ToList();
        return new RiepilogoClientiDto(anno, mese, stato, clienti, clienti.Sum(c => c.Minuti), clienti.Sum(c => c.Imponibile),
            clienti.Sum(c => c.Iva), clienti.Sum(c => c.Totale));
    }

    private IQueryable<ReportClienteMese> Salvati(int anno, int mese) => db.ReportClientiMese.AsNoTracking()
        .Where(r => r.PeriodoMensile!.Anno == anno && r.PeriodoMensile.Mese == mese);

    private Task<decimal> AliquotaAziendaAsync(CancellationToken ct)
        => db.Aziende.AsNoTracking().Where(a => a.Id == azienda.Id).Select(a => a.AliquotaIva).FirstAsync(ct);

    private static FatturazioneDto Fatturazione(ReportClienteMese? r, decimal totale) => r is null
        ? new FatturazioneDto(StatoFatturazione.DaFatturare, null, null, null, null, false)
        : new FatturazioneDto(r.StatoFatturazione, r.NumeroFattura, r.DataFattura, r.TotaleFatturato, r.NoteFatturazione,
            r.StatoFatturazione == StatoFatturazione.Fatturato && r.TotaleFatturato is { } f && f != totale);

    private async Task<List<ReportCliente>> CostruisciAsync(int anno, int mese, int? clienteId, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var stato = await periodi.StatoDiAsync(dal, ct);
        var a = await db.Aziende.AsNoTracking().FirstAsync(x => x.Id == azienda.Id, ct);
        var sede = a.SedeVia is null ? null : $"{a.SedeVia}, {a.SedeCap} {a.SedeComune} ({a.SedeProvincia})";
        var datiAzienda = new DatiAziendaReport(a.RagioneSociale, a.PartitaIva, sede);

        var q = db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al);
        if (clienteId is { } cid) q = q.Where(i => i.ClienteId == cid);
        var interventi = await q
            .Include(i => i.Dipendente).Include(i => i.IndirizzoCliente).Include(i => i.Mezzo)
            .Include(i => i.Attivita).ThenInclude(r => r.TipoAttivita)
            .Include(i => i.Attrezzature).ThenInclude(u => u.Attrezzatura)
            .OrderBy(i => i.Data).ThenBy(i => i.Id).AsSplitQuery().ToListAsync(ct);

        var sq = Salvati(anno, mese);
        if (clienteId is { } c2) sq = sq.Where(r => r.ClienteId == c2);
        var salvati = await sq.ToDictionaryAsync(r => r.ClienteId, ct);

        var idsClienti = interventi.Select(i => i.ClienteId).Concat(salvati.Keys).Distinct().ToList();
        var clienti = await db.Clienti.AsNoTracking().Where(x => idsClienti.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var aliquotaAzienda = a.AliquotaIva;

        var report = new List<ReportCliente>();
        foreach (var idCliente in idsClienti)
        {
            var cli = clienti[idCliente];
            var dei = interventi.Where(i => i.ClienteId == idCliente).ToList();
            var salvato = salvati.GetValueOrDefault(idCliente);
            var aliquota = stato == StatoPeriodo.Chiuso && salvato is not null ? salvato.AliquotaIva : aliquotaAzienda;

            var sezioni = dei.GroupBy(i => i.IndirizzoClienteId)
                .Select(g =>
                {
                    var ind = g.First().IndirizzoCliente!;
                    var righe = g.Select(Intervento).ToList();
                    return new SezioneIndirizzoReport(ind.Id, ind.Etichetta, ind.IndirizzoCompleto, righe,
                        righe.Sum(r => r.Minuti), righe.Sum(r => r.Totale));
                })
                .OrderBy(s => s.Interventi[0].Data).ThenBy(s => s.IndirizzoId).ToList();

            var perAttivita = dei.SelectMany(i => i.Attivita)
                .GroupBy(r => r.TipoAttivita!.Nome)
                .Select(g => new RiepilogoVoceReport(g.Key, g.Sum(r => r.Minuti), g.Sum(r => r.Importo)))
                .OrderByDescending(v => v.Minuti).ThenBy(v => v.Voce).ToList();
            var perDipendente = dei.GroupBy(i => i.DipendenteId)
                .Select(g => new RiepilogoVoceReport($"{g.First().Dipendente!.Nome} {g.First().Dipendente!.Cognome}",
                    g.Sum(i => i.MinutiTotali), g.Sum(i => i.ImportoManodopera)))
                .OrderByDescending(v => v.Minuti).ThenBy(v => v.Voce).ToList();

            var imponibile = dei.Sum(i => i.ImportoTotale);
            var iva = ReportClienteMese.CalcolaIva(imponibile, aliquota);
            report.Add(new ReportCliente(datiAzienda,
                new DatiClienteReport(cli.Id, cli.Nome, cli.Tipo, cli.PartitaIva, cli.CodiceFiscale, cli.CodiceSdi, cli.Pec, cli.Email),
                anno, mese, stato, stato != StatoPeriodo.Chiuso, sezioni, perAttivita, perDipendente,
                dei.Sum(i => i.MinutiTotali), dei.Sum(i => i.ImportoManodopera), dei.Sum(i => i.ImportoAttrezzature),
                dei.Sum(i => i.ImportoTrasferta), imponibile, aliquota, iva, imponibile + iva,
                Fatturazione(salvato, imponibile + iva)));
        }
        return report.OrderByDescending(r => r.Imponibile).ThenBy(r => r.Cliente.Nome).ToList();
    }

    private static InterventoReport Intervento(Intervento i) => new(i.Id, i.Data, i.DipendenteId,
        $"{i.Dipendente!.Nome} {i.Dipendente.Cognome}",
        i.Attivita.OrderBy(r => r.Ordine).Select(r => new RigaReport(r.TipoAttivita!.Nome, r.Descrizione, r.Minuti,
            r.TariffaApplicata, r.Importo)).ToList(),
        i.Attrezzature.OrderBy(u => u.Id).Select(u => new UtilizzoReport(u.Attrezzatura!.Nome, u.Quantita,
            u.Attrezzatura.UnitaMisura, u.CostoApplicato, u.Importo)).ToList(),
        i.Mezzo is null ? null : new TrasfertaReport(i.Mezzo.Nome, i.KmTrasferta, i.CostoKmApplicato, i.ImportoTrasferta),
        i.MinutiTotali, i.ImportoTotale);
}
