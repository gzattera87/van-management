using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <param name="MinutiSenzaTariffa">Minuti a ore in giorni senza una tariffa in vigore: mancano dal maturato.</param>
public record PersonaRiepilogoDto(int DipendenteId, string Nome, int MinutiAOre, int MinutiACorpo, int MinutiSenzaTariffa);

/// <param name="ACorpo">Tutti i costi esterni del fornitore, non solo i compensi a corpo: le sue fatture li comprendono.</param>
/// <param name="Fatturato">Imponibile delle fatture ricevute, meno le note di credito.</param>
/// <param name="Differenza">Positiva: ancora da fatturare.</param>
public record RigaRiepilogoDto(int SoggettoId, string Fornitore, List<PersonaRiepilogoDto> Persone, decimal AOre,
    decimal ACorpo, decimal Maturato, decimal Fatturato, decimal Differenza, bool Parziale);

public record RiepilogoCollaboratoriDto(string Dal, string Al, List<RigaRiepilogoDto> Righe);

/// <summary>
/// /aziende/{aziendaId}/admin/collaboratori/riepilogo?dal=2027-01&amp;al=2027-03: compenso maturato e fatture ricevute per
/// fornitore collegato. È un controllo, non un documento: non crea scadenze.
/// </summary>
public static class CollaboratoriEndpoints
{
    private const int MesiMassimi = 12;
    private const string FormatoMese = "yyyy-MM";

    public static void MapCollaboratori(this RouteGroupBuilder g) => g.MapGet("/riepilogo", RiepilogoAsync);

    /// <summary>Primo giorno del mese; il predefinito se manca, null se non è valido.</summary>
    private static DateOnly? Mese(string? testo, DateOnly predefinito)
        => string.IsNullOrWhiteSpace(testo) ? predefinito
            : DateOnly.TryParseExact(testo, FormatoMese, CultureInfo.InvariantCulture, DateTimeStyles.None, out var m)
                && m.Year is >= 2000 and <= 2100 ? m : null;

    private static async Task<IResult> RiepilogoAsync(string? dal, string? al, AllestimentiDbContext db,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        // Da gennaio: le fatture arrivano spesso il mese dopo.
        if (Mese(al, new DateOnly(oggi.Year, oggi.Month, 1)) is not { } ultimo) return Esiti.Campo("al", "Mese non valido");
        if (Mese(dal, new DateOnly(ultimo.Year, 1, 1)) is not { } inizio) return Esiti.Campo("dal", "Mese non valido");
        if (ultimo < inizio) return Esiti.Campo("al", "Il mese finale precede quello iniziale");
        if ((ultimo.Year - inizio.Year) * 12 + ultimo.Month - inizio.Month >= MesiMassimi)
            return Esiti.Campo("al", $"Al massimo {MesiMassimi} mesi");
        var fine = ultimo.AddMonths(1).AddDays(-1);

        var persone = await db.Dipendenti.AsNoTracking().Where(d => d.Rapporto == RapportoPersona.Collaboratore)
            .OrderBy(d => d.Cognome).ThenBy(d => d.Nome).ThenBy(d => d.Id)
            .Select(d => new { d.Id, Nome = d.Nome + " " + d.Cognome, SoggettoId = d.SoggettoId!.Value }).ToListAsync(ct);
        var idPersone = persone.Select(p => p.Id).ToList();
        var idFornitori = persone.Select(p => p.SoggettoId).Distinct().ToList();

        var ore = await db.RegistrazioniOre.AsNoTracking()
            .Where(r => idPersone.Contains(r.DipendenteId) && r.Data >= inizio && r.Data <= fine).ToListAsync(ct);
        var aCorpo = await OreACorpo.CaricaAsync(db, ct);
        var tariffa = await new CaricatoreConsuntivo(db).CostiRealiAsync(ore, ct);
        var orePer = ore.ToLookup(r => r.DipendenteId);

        var fornitori = await db.Soggetti.AsNoTracking().Where(s => idFornitori.Contains(s.Id))
            .OrderBy(s => s.NomeCompleto).ThenBy(s => s.Id).Select(s => new { s.Id, s.NomeCompleto }).ToListAsync(ct);
        var costi = await db.CostiCommessa.AsNoTracking()
            .Where(c => c.FornitoreId != null && idFornitori.Contains(c.FornitoreId.Value) && c.Data >= inizio && c.Data <= fine)
            .GroupBy(c => c.FornitoreId!.Value).Select(g => new { g.Key, Importo = g.Sum(c => c.Importo) })
            .ToDictionaryAsync(x => x.Key, x => x.Importo, ct);
        var fatture = await db.FattureFornitore.AsNoTracking()
            .Where(f => idFornitori.Contains(f.FornitoreId) && f.Data >= inizio && f.Data <= fine)
            .GroupBy(f => f.FornitoreId)
            .Select(g => new
            {
                g.Key,
                Imponibile = g.Sum(f => f.TipoDocumento == FatturaFornitore.NotaCredito ? -f.Imponibile : f.Imponibile),
            })
            .ToDictionaryAsync(x => x.Key, x => x.Imponibile, ct);

        var righe = fornitori.Select(s =>
        {
            var sue = persone.Where(p => p.SoggettoId == s.Id).ToList();
            var importoOre = 0m;
            var dettaglio = sue.Select(p =>
            {
                var comprese = orePer[p.Id].Where(aCorpo.Comprende).Sum(r => r.Minuti);
                var aOre = orePer[p.Id].Where(r => !aCorpo.Comprende(r)).Select(r => (r.Minuti, Tariffa: tariffa(r))).ToList();
                importoOre += aOre.Sum(r => r.Tariffa is { } t ? CalcolatoreConsuntivo.CostoOre(r.Minuti, t) : 0);
                return new PersonaRiepilogoDto(p.Id, p.Nome, aOre.Sum(r => r.Minuti), comprese,
                    aOre.Where(r => r.Tariffa is null).Sum(r => r.Minuti));
            }).ToList();
            var esterni = costi.GetValueOrDefault(s.Id);
            var fatturato = fatture.GetValueOrDefault(s.Id);
            var maturato = importoOre + esterni;
            return new RigaRiepilogoDto(s.Id, s.NomeCompleto, dettaglio, importoOre, esterni, maturato, fatturato,
                maturato - fatturato, dettaglio.Any(p => p.MinutiSenzaTariffa > 0));
        }).ToList();

        return Results.Ok(new RiepilogoCollaboratoriDto(inizio.ToString(FormatoMese, CultureInfo.InvariantCulture),
            ultimo.ToString(FormatoMese, CultureInfo.InvariantCulture), righe));
    }
}
