using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Modello del report (unico per JSON, PDF ed Excel) ---

public record DatiAziendaReport(string RagioneSociale, string? PartitaIva, string? Sede);
public record DatiClienteReport(int Id, string Nome, TipoCliente Tipo, string? PartitaIva, string? CodiceFiscale,
    string? CodiceSdi, string? Pec, string? Email);
/// <summary>Le voci con <c>Compresa</c> sono comprese nel canone del cliente: nel PDF si mostrano senza importo.</summary>
public record RigaReport(string Attivita, string? Descrizione, int Minuti, decimal Tariffa, decimal Importo, bool Compresa = false);
public record UtilizzoReport(string Attrezzatura, decimal Quantita, string Unita, decimal Costo, decimal Importo, bool Compreso = false);
public record TrasfertaReport(string Mezzo, decimal? Km, decimal? CostoKm, decimal Importo, bool Compresa = false);
public record InterventoReport(int Id, DateOnly Data, int DipendenteId, string Dipendente, List<RigaReport> Attivita,
    List<UtilizzoReport> Attrezzature, TrasfertaReport? Trasferta, int Minuti, decimal Totale);
public record SezioneIndirizzoReport(int IndirizzoId, string? Etichetta, string Indirizzo, List<InterventoReport> Interventi,
    int Minuti, decimal Subtotale);
public record RiepilogoVoceReport(string Voce, int Minuti, decimal Importo, bool Compresa = false);
public record FatturazioneDto(StatoFatturazione Stato, string? NumeroFattura, DateOnly? DataFattura, decimal? TotaleFatturato,
    string? Note, bool TotaleCambiato);

/// <summary>
/// Canone applicato a un cliente nel mese. <c>Importo</c> è il canone (eventualmente modificato), <c>Extra</c> le voci non
/// comprese a consuntivo, <c>ValoreConsuntivoCompreso</c> il valore di quanto compreso: solo per l'amministratore, mai nel PDF.
/// </summary>
public record CanoneReport(int ContrattoId, DateOnly Dal, DateOnly? Al, decimal Importo, bool Modificato, decimal Extra,
    decimal ValoreConsuntivoCompreso, bool ComprendeTrasferte, bool ComprendeAttrezzature, List<string> AttivitaComprese);

/// <summary>
/// Con un canone, Manodopera, Attrezzature e Trasferte contano solo le voci extra (non comprese) e
/// Imponibile = canone + extra.
/// </summary>
public record ReportCliente(DatiAziendaReport Azienda, DatiClienteReport Cliente, int Anno, int Mese, StatoPeriodo StatoPeriodo,
    bool Provvisorio, List<SezioneIndirizzoReport> Indirizzi, List<RiepilogoVoceReport> PerAttivita,
    List<RiepilogoVoceReport> PerDipendente, int Minuti, decimal Manodopera, decimal Attrezzature, decimal Trasferte,
    decimal Imponibile, decimal AliquotaIva, decimal Iva, decimal Totale, FatturazioneDto Fatturazione,
    CanoneReport? Canone = null);

/// <summary>Riga del riepilogo per cliente del mese; i campi di canone sono valorizzati solo per i clienti a canone.</summary>
public record RiepilogoClienteDto(int ClienteId, string Nome, int Minuti, decimal Manodopera, decimal Attrezzature,
    decimal Trasferte, decimal Imponibile, decimal Iva, decimal Totale, FatturazioneDto Fatturazione,
    decimal? Canone = null, decimal? Extra = null, decimal? ValoreConsuntivoCompreso = null);
public record RiepilogoClientiDto(int Anno, int Mese, StatoPeriodo Stato, List<RiepilogoClienteDto> Clienti, int Minuti,
    decimal Imponibile, decimal Iva, decimal Totale);

/// <summary>
/// Costruisce il report dei clienti di un mese dall'azienda corrente: dettaglio dagli interventi, IVA sull'imponibile del
/// cliente con l'aliquota delle impostazioni (mesi aperti) o quella salvata alla chiusura (mesi chiusi). Per i clienti con
/// un contratto di canone attivo nel mese applica canone ed extra; nei mesi chiusi il contratto e l'importo del canone sono
/// quelli salvati alla chiusura.
/// </summary>
public sealed class ReportClienteBuilder(RapportiniDbContext db, IAziendaCorrente azienda, IStatoPeriodo periodi)
{
    /// <summary>Report di un cliente; null se il cliente non esiste nell'azienda o non ha nulla nel mese.</summary>
    public async Task<ReportCliente?> ClienteAsync(int anno, int mese, int clienteId, CancellationToken ct)
        => (await CostruisciAsync(anno, mese, clienteId, ct)).SingleOrDefault();

    /// <summary>Report di tutti i clienti del mese, per imponibile decrescente.</summary>
    public Task<List<ReportCliente>> MeseAsync(int anno, int mese, CancellationToken ct) => CostruisciAsync(anno, mese, null, ct);

    /// <summary>
    /// Riepilogo per cliente: per i mesi chiusi i totali salvati alla chiusura, altrimenti calcolati dagli interventi e dai canoni.
    /// </summary>
    public async Task<RiepilogoClientiDto> RiepilogoAsync(int anno, int mese, CancellationToken ct)
    {
        var (dal, _) = PeriodoMensile.Intervallo(anno, mese);
        var stato = await periodi.StatoDiAsync(dal, ct);
        List<RiepilogoClienteDto> clienti;
        if (stato == StatoPeriodo.Chiuso)
        {
            var salvati = await Salvati(anno, mese).Include(r => r.Cliente).ToListAsync(ct);
            clienti = salvati.Select(r => new RiepilogoClienteDto(r.ClienteId, r.Cliente!.Nome, r.Minuti, r.ImportoManodopera,
                r.ImportoAttrezzature, r.ImportoTrasferta, r.Imponibile, r.Iva, r.Totale, Fatturazione(r, r.Totale),
                r.ContrattoCanoneId is null ? null : r.ImportoCanone, r.ContrattoCanoneId is null ? null : r.ImportoExtra,
                r.ValoreConsuntivoCompreso)).ToList();
        }
        else
            clienti = (await CostruisciAsync(anno, mese, null, ct)).Select(r => new RiepilogoClienteDto(r.Cliente.Id, r.Cliente.Nome,
                r.Minuti, r.Manodopera, r.Attrezzature, r.Trasferte, r.Imponibile, r.Iva, r.Totale, r.Fatturazione,
                r.Canone?.Importo, r.Canone?.Extra, r.Canone?.ValoreConsuntivoCompreso)).ToList();
        clienti = clienti.OrderByDescending(c => c.Imponibile).ThenBy(c => c.Nome).ToList();
        return new RiepilogoClientiDto(anno, mese, stato, clienti, clienti.Sum(c => c.Minuti), clienti.Sum(c => c.Imponibile),
            clienti.Sum(c => c.Iva), clienti.Sum(c => c.Totale));
    }

    private IQueryable<ReportClienteMese> Salvati(int anno, int mese) => db.ReportClientiMese.AsNoTracking()
        .Where(r => r.PeriodoMensile!.Anno == anno && r.PeriodoMensile.Mese == mese);

    private static FatturazioneDto Fatturazione(ReportClienteMese? r, decimal totale) => r is null
        ? new FatturazioneDto(StatoFatturazione.DaFatturare, null, null, null, null, false)
        : new FatturazioneDto(r.StatoFatturazione, r.NumeroFattura, r.DataFattura, r.TotaleFatturato, r.NoteFatturazione,
            r.StatoFatturazione == StatoFatturazione.Fatturato && r.TotaleFatturato is { } f && f != totale);

    /// <summary>Contratto per cliente: nei mesi chiusi quello salvato alla chiusura, altrimenti quello attivo nel mese.</summary>
    private async Task<Dictionary<int, ContrattoCanone>> ContrattiAsync(DateOnly dal, DateOnly al, int? clienteId, StatoPeriodo stato,
        Dictionary<int, ReportClienteMese> salvati, CancellationToken ct)
    {
        var q = db.ContrattiCanone.AsNoTracking().Include(c => c.Attivita).ThenInclude(a => a.TipoAttivita).AsQueryable();
        if (stato == StatoPeriodo.Chiuso)
        {
            var ids = salvati.Values.Where(r => r.ContrattoCanoneId is not null).Select(r => r.ContrattoCanoneId!.Value).ToList();
            q = q.Where(c => ids.Contains(c.Id));
        }
        else
        {
            q = q.Where(c => c.Dal <= al && (c.Al == null || c.Al >= dal));
            if (clienteId is { } cid) q = q.Where(c => c.ClienteId == cid);
        }
        return (await q.ToListAsync(ct)).GroupBy(c => c.ClienteId).ToDictionary(g => g.Key, g => g.First());
    }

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
            .Include(i => i.Attrezzature).ThenInclude(u => u.Attrezzatura!.UnitaMisura)
            .OrderBy(i => i.Data).ThenBy(i => i.Id).AsSplitQuery().ToListAsync(ct);

        var sq = Salvati(anno, mese);
        if (clienteId is { } c2) sq = sq.Where(r => r.ClienteId == c2);
        var salvati = await sq.ToDictionaryAsync(r => r.ClienteId, ct);
        var contratti = await ContrattiAsync(dal, al, clienteId, stato, salvati, ct);

        // Un cliente è nel report se ha interventi, una riga salvata (solo mesi chiusi: nei mesi aperti è un residuo o una
        // modifica del canone) o un canone attivo; un cliente disattivato rientra solo per gli interventi.
        var conInterventi = interventi.Select(i => i.ClienteId).ToHashSet();
        var idsBase = conInterventi.Concat(stato == StatoPeriodo.Chiuso ? salvati.Keys : []).ToHashSet();
        var idsTutti = idsBase.Concat(contratti.Keys).Distinct().ToList();
        var clienti = await db.Clienti.AsNoTracking().Where(x => idsTutti.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var idsClienti = idsTutti.Where(id => clienti.TryGetValue(id, out var c) && (idsBase.Contains(id) || c.Attivo)).ToList();
        var aliquotaAzienda = a.AliquotaIva;

        var report = new List<ReportCliente>();
        foreach (var idCliente in idsClienti)
        {
            var cli = clienti[idCliente];
            var dei = interventi.Where(i => i.ClienteId == idCliente).ToList();
            var salvato = salvati.GetValueOrDefault(idCliente);
            var contratto = contratti.GetValueOrDefault(idCliente);
            var aliquota = stato == StatoPeriodo.Chiuso && salvato is not null ? salvato.AliquotaIva : aliquotaAzienda;
            var comprese = contratto?.Attivita.Select(x => x.TipoAttivitaId).ToHashSet() ?? [];

            var sezioni = dei.GroupBy(i => i.IndirizzoClienteId)
                .Select(g =>
                {
                    var ind = g.First().IndirizzoCliente!;
                    var righe = g.Select(i => Intervento(i, contratto, comprese)).ToList();
                    return new SezioneIndirizzoReport(ind.Id, ind.Etichetta, ind.IndirizzoCompleto, righe,
                        righe.Sum(r => r.Minuti), righe.Sum(r => r.Totale));
                })
                .OrderBy(s => s.Interventi[0].Data).ThenBy(s => s.IndirizzoId).ToList();

            var perAttivita = dei.SelectMany(i => i.Attivita)
                .GroupBy(r => (r.TipoAttivita!.Nome, Compresa: comprese.Contains(r.TipoAttivitaId)))
                .Select(g => new RiepilogoVoceReport(g.Key.Nome, g.Sum(r => r.Minuti), g.Sum(r => r.Importo), g.Key.Compresa))
                .OrderByDescending(v => v.Minuti).ThenBy(v => v.Voce).ToList();
            var perDipendente = dei.GroupBy(i => i.DipendenteId)
                .Select(g => new RiepilogoVoceReport($"{g.First().Dipendente!.Nome} {g.First().Dipendente!.Cognome}",
                    g.Sum(i => i.MinutiTotali), g.Sum(i => i.ImportoManodopera)))
                .OrderByDescending(v => v.Minuti).ThenBy(v => v.Voce).ToList();

            var manodopera = dei.Sum(i => i.ImportoManodopera);
            var attrezzature = dei.Sum(i => i.ImportoAttrezzature);
            var trasferte = dei.Sum(i => i.ImportoTrasferta);
            var imponibile = dei.Sum(i => i.ImportoTotale);
            CanoneReport? canone = null;
            if (contratto is not null)
            {
                var manodoperaCompresa = dei.SelectMany(i => i.Attivita).Where(r => comprese.Contains(r.TipoAttivitaId)).Sum(r => r.Importo);
                var compreso = manodoperaCompresa + (contratto.ComprendeAttrezzature ? attrezzature : 0)
                    + (contratto.ComprendeTrasferte ? trasferte : 0);
                manodopera -= manodoperaCompresa;
                if (contratto.ComprendeAttrezzature) attrezzature = 0;
                if (contratto.ComprendeTrasferte) trasferte = 0;
                var extra = manodopera + attrezzature + trasferte;
                // Importo del canone: quello salvato se modificato dall'amministratore (o se il mese è chiuso), altrimenti del contratto.
                var modificato = salvato is { CanoneModificato: true } && salvato.ContrattoCanoneId == contratto.Id;
                var importo = stato == StatoPeriodo.Chiuso && salvato is not null || modificato
                    ? salvato!.ImportoCanone : contratto.ImportoMensile;
                imponibile = importo + extra;
                canone = new CanoneReport(contratto.Id, contratto.Dal, contratto.Al, importo, modificato, extra, compreso,
                    contratto.ComprendeTrasferte, contratto.ComprendeAttrezzature,
                    contratto.Attivita.Select(x => x.TipoAttivita!.Nome).OrderBy(n => n).ToList());
            }

            var iva = ReportClienteMese.CalcolaIva(imponibile, aliquota);
            report.Add(new ReportCliente(datiAzienda,
                new DatiClienteReport(cli.Id, cli.Nome, cli.Tipo, cli.PartitaIva, cli.CodiceFiscale, cli.CodiceSdi, cli.Pec, cli.Email),
                anno, mese, stato, stato != StatoPeriodo.Chiuso, sezioni, perAttivita, perDipendente,
                dei.Sum(i => i.MinutiTotali), manodopera, attrezzature, trasferte, imponibile, aliquota, iva, imponibile + iva,
                Fatturazione(salvato, imponibile + iva), canone));
        }
        return report.OrderByDescending(r => r.Imponibile).ThenBy(r => r.Cliente.Nome).ToList();
    }

    private static InterventoReport Intervento(Intervento i, ContrattoCanone? contratto, HashSet<int> comprese) => new(i.Id, i.Data,
        i.DipendenteId, $"{i.Dipendente!.Nome} {i.Dipendente.Cognome}",
        i.Attivita.OrderBy(r => r.Ordine).Select(r => new RigaReport(r.TipoAttivita!.Nome, r.Descrizione, r.Minuti,
            r.TariffaApplicata, r.Importo, comprese.Contains(r.TipoAttivitaId))).ToList(),
        i.Attrezzature.OrderBy(u => u.Id).Select(u => new UtilizzoReport(u.Attrezzatura!.Nome, u.Quantita,
            u.Attrezzatura.UnitaMisura!.Sigla, u.CostoApplicato, u.Importo, contratto?.ComprendeAttrezzature == true)).ToList(),
        i.Mezzo is null ? null : new TrasfertaReport(i.Mezzo.Nome, i.KmTrasferta, i.CostoKmApplicato, i.ImportoTrasferta,
            contratto?.ComprendeTrasferte == true),
        i.MinutiTotali, i.ImportoTotale);
}
