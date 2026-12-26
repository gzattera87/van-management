using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti: solo ore, nessun importo ---

public record AssenzaOreDto(TipoAssenza Tipo, int Minuti);
public record GiornoProspettoDto(DateOnly Data, bool Lavorativo);
public record CellaOreDto(DateOnly Data, int MinutiLavorati, List<AssenzaOreDto> Assenze);
/// <summary>Totali: <see cref="Assenze"/> ha sempre tutti i tipi, nell'ordine dell'enum (anche a zero).</summary>
public record TotaliOreDto(int MinutiLavorati, List<AssenzaOreDto> Assenze, int MinutiTotali);
public record RigaProspettoDto(int Id, string Nome, decimal OreGiornata, List<CellaOreDto> Celle, TotaliOreDto Totali);
/// <summary>
/// Prospetto ore del mese: una riga per dipendente e una cella per giorno, con i totali per riga
/// (<see cref="RigaProspettoDto.Totali"/>), per colonna (<see cref="TotaliGiorni"/>) e del mese (<see cref="Totali"/>).
/// <see cref="Provvisorio"/> se il mese non è chiuso. I <see cref="Collaboratori"/> sono a parte: non entrano nei totali né
/// nel file per il consulente.
/// </summary>
public record ProspettoOreDto(int Anno, int Mese, bool Provvisorio, List<GiornoProspettoDto> Giorni,
    List<RigaProspettoDto> Dipendenti, List<TotaliOreDto> TotaliGiorni, TotaliOreDto Totali,
    List<RigaProspettoDto> Collaboratori);

/// <summary>
/// Costruisce il prospetto dell'azienda corrente (query filtrate): ore lavorate dalle registrazioni, ore di assenza per
/// tipo (una giornata intera vale le ore giornaliere del dipendente). Compaiono i dipendenti attivi che registrano le ore
/// e chiunque abbia ore o assenze nel mese.
/// </summary>
public sealed class ProspettoOreBuilder(AllestimentiDbContext db)
{
    public async Task<ProspettoOreDto> CostruisciAsync(int anno, int mese, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var stato = await db.PeriodiMensili.AsNoTracking().Where(p => p.Anno == anno && p.Mese == mese)
            .Select(p => (StatoPeriodo?)p.Stato).FirstOrDefaultAsync(ct) ?? StatoPeriodo.Aperto;

        var lavorati = await db.RegistrazioniOre.AsNoTracking().Where(r => r.Data >= dal && r.Data <= al)
            .GroupBy(r => new { r.DipendenteId, r.Data })
            .Select(x => new { x.Key.DipendenteId, x.Key.Data, Minuti = x.Sum(r => r.Minuti) })
            .ToDictionaryAsync(x => (x.DipendenteId, x.Data), x => x.Minuti, ct);
        var elencoAssenze = await db.Assenze.AsNoTracking().Where(x => x.Data >= dal && x.Data <= al).ToListAsync(ct);

        var conDati = lavorati.Keys.Select(k => k.DipendenteId).Concat(elencoAssenze.Select(a => a.DipendenteId)).Distinct().ToList();
        var dipendenti = await db.Dipendenti.AsNoTracking()
            .Where(d => (d.Attivo && d.RegistraOre) || conDati.Contains(d.Id))
            .OrderBy(d => d.Cognome).ThenBy(d => d.Nome).ThenBy(d => d.Id)
            .Select(d => new { d.Id, Nome = d.Nome + " " + d.Cognome, d.OreGiornata, d.Rapporto }).ToListAsync(ct);
        var ore = dipendenti.ToDictionary(d => d.Id, d => d.OreGiornata);

        var assenze = elencoAssenze.GroupBy(x => (x.DipendenteId, x.Data))
            .ToDictionary(g => g.Key, g => g.GroupBy(x => x.Tipo).OrderBy(t => t.Key)
                .Select(t => new AssenzaOreDto(t.Key, t.Sum(x => x.MinutiEffettivi(ore.GetValueOrDefault(g.Key.DipendenteId, 8m)))))
                .ToList());

        var giorni = new List<GiornoProspettoDto>();
        for (var d = dal; d <= al; d = d.AddDays(1)) giorni.Add(new(d, FestivitaItaliane.ELavorativo(d)));

        List<RigaProspettoDto> Righe(RapportoPersona rapporto) => [.. dipendenti.Where(p => p.Rapporto == rapporto).Select(p =>
        {
            var celle = giorni.Select(g => new CellaOreDto(g.Data, lavorati.GetValueOrDefault((p.Id, g.Data)),
                assenze.GetValueOrDefault((p.Id, g.Data)) ?? [])).ToList();
            return new RigaProspettoDto(p.Id, p.Nome, p.OreGiornata, celle, Totali(celle));
        })];
        var righe = Righe(RapportoPersona.Dipendente);
        var totaliGiorni = giorni.Select((_, n) => Totali(righe.Select(r => r.Celle[n]))).ToList();
        return new ProspettoOreDto(anno, mese, stato != StatoPeriodo.Chiuso, giorni, righe, totaliGiorni,
            Totali(righe.SelectMany(r => r.Celle)), Righe(RapportoPersona.Collaboratore));
    }

    private static TotaliOreDto Totali(IEnumerable<CellaOreDto> celle)
    {
        var elenco = celle.ToList();
        var lavorati = elenco.Sum(c => c.MinutiLavorati);
        var assenze = Enum.GetValues<TipoAssenza>()
            .Select(t => new AssenzaOreDto(t, elenco.SelectMany(c => c.Assenze).Where(a => a.Tipo == t).Sum(a => a.Minuti))).ToList();
        return new TotaliOreDto(lavorati, assenze, lavorati + assenze.Sum(a => a.Minuti));
    }
}

/// <summary>
/// Excel per il consulente del lavoro: un foglio per l'intero mese, un blocco di righe per dipendente (ore lavorate, una
/// riga per tipo di assenza presente, totale) e una colonna per giorno. Senza i collaboratori. Solo ore, in centesimi d'ora: nessun importo.
/// </summary>
public static class ProspettoOreExcel
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private const string FormatoOre = "0.00";

    public static string NomeFile(int anno, int mese) => $"Ore_{anno:0000}-{mese:00}.xlsx";

    public static string Voce(TipoAssenza t) => t switch
    {
        TipoAssenza.Ferie => "Ferie",
        TipoAssenza.Permesso => "Permesso",
        TipoAssenza.Malattia => "Malattia",
        TipoAssenza.Infortunio => "Infortunio",
        _ => "Altro",
    };

    public static byte[] Genera(ProspettoOreDto p)
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet($"Ore {p.Anno:0000}-{p.Mese:00}");
        var nGiorni = p.Giorni.Count;
        var colTotale = 3 + nGiorni;

        ws.Cell(1, 1).Value = p.Provvisorio ? "Dipendente (Provvisorio)" : "Dipendente";
        ws.Cell(1, 2).Value = "Voce";
        for (var n = 0; n < nGiorni; n++)
            ws.Cell(1, 3 + n).Value = p.Giorni[n].Data.ToString("dd ddd", It);
        ws.Cell(1, colTotale).Value = "Totale";

        var riga = 2;
        void Riga(string dipendente, string voce, IEnumerable<int> minuti, int totale, bool grassetto = false)
        {
            ws.Cell(riga, 1).Value = dipendente;
            ws.Cell(riga, 2).Value = voce;
            var n = 0;
            foreach (var m in minuti)
            {
                if (m != 0) ws.Cell(riga, 3 + n).Value = Ore(m);
                n++;
            }
            ws.Cell(riga, colTotale).Value = Ore(totale);
            if (grassetto) ws.Row(riga).Style.Font.Bold = true;
            riga++;
        }
        void Blocco(string nome, List<CellaOreDto> celle, TotaliOreDto totali)
        {
            Riga(nome, "Lavorate", celle.Select(c => c.MinutiLavorati), totali.MinutiLavorati);
            foreach (var a in totali.Assenze.Where(a => a.Minuti != 0))
                Riga(nome, Voce(a.Tipo), celle.Select(c => c.Assenze.Where(x => x.Tipo == a.Tipo).Sum(x => x.Minuti)), a.Minuti);
            Riga(nome, "Totale", celle.Select(c => c.MinutiLavorati + c.Assenze.Sum(x => x.Minuti)), totali.MinutiTotali, true);
        }

        foreach (var d in p.Dipendenti) Blocco(d.Nome, d.Celle, d.Totali);
        var tutte = p.Giorni.Select((g, n) => new CellaOreDto(g.Data, p.TotaliGiorni[n].MinutiLavorati,
            p.TotaliGiorni[n].Assenze.Where(a => a.Minuti != 0).ToList())).ToList();
        Blocco("Tutti", tutte, p.Totali);

        ws.Cell(riga + 1, 1).Value = "Un'assenza a giornata intera vale le ore giornaliere del dipendente.";
        if (p.Provvisorio) ws.Cell(riga + 2, 1).Value = "Provvisorio: il mese non è ancora chiuso.";

        ws.Range(2, 3, Math.Max(riga - 1, 2), colTotale).Style.NumberFormat.Format = FormatoOre;
        for (var n = 0; n < nGiorni; n++)
            if (!p.Giorni[n].Lavorativo)
                ws.Range(1, 3 + n, Math.Max(riga - 1, 1), 3 + n).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEEEEE");
        ws.Column(colTotale).Style.Font.Bold = true;
        ws.Row(1).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.SheetView.FreezeColumns(2);
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>Minuti in ore decimali (2 cifre): 90 → 1,50.</summary>
    public static decimal Ore(int minuti) => Math.Round(minuti / 60m, 2, MidpointRounding.AwayFromZero);
}

public static class ProspettoOreEndpoints
{
    /// <summary>/aziende/{aziendaId}/admin/prospetto-ore: griglia del mese ed export per il consulente.</summary>
    public static void MapProspettoOre(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (int anno, int mese, ProspettoOreBuilder builder, CancellationToken ct) =>
            PeriodiEndpoints.MeseNonValido(anno, mese) ?? Results.Ok(await builder.CostruisciAsync(anno, mese, ct)));

        g.MapGet("/excel", async (int anno, int mese, ProspettoOreBuilder builder, CancellationToken ct) =>
            PeriodiEndpoints.MeseNonValido(anno, mese) ?? Results.File(
                ProspettoOreExcel.Genera(await builder.CostruisciAsync(anno, mese, ct)),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ProspettoOreExcel.NomeFile(anno, mese)));
    }
}
