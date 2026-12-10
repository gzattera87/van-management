using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

/// <summary>
/// Unità di misura, attività e attrezzature di esempio per ogni nuova azienda (valori indicativi, l'amministratore li
/// corregge). Idempotente: non inserisce nulla in un catalogo già popolato.
/// Le aziende esistenti li ricevono dagli script delle migration Anagrafiche e UnitaMisura.
/// </summary>
public sealed class DatiInizialiAzienda(RapportiniDbContext db) : IDatiInizialiAzienda
{
    public static readonly string[] Attivita =
    [
        "Tosatura prato", "Potatura siepi", "Potatura alberi", "Pulizia aiuole", "Raccolta foglie",
        "Irrigazione", "Semina e trapianti", "Trattamenti", "Sopralluogo", "Progettazione",
    ];

    /// <summary>In ordine di visualizzazione; quella delle ore è l'unità di sistema.</summary>
    public static readonly (string Sigla, string? Descrizione)[] Unita =
    [
        (UnitaMisura.SiglaOre, "ore"), ("pz", "pezzo"), ("sacco", null), ("viaggio", null), ("m³", "metro cubo"),
        ("kg", "chilogrammo"), ("l", "litro"), ("m", "metro"),
    ];

    public static readonly (string Nome, TipoCosto Tipo, decimal Costo, string Unita)[] Attrezzature =
    [
        ("Tosaerba", TipoCosto.Orario, 4.00m, UnitaMisura.SiglaOre),
        ("Trattorino rasaerba", TipoCosto.Orario, 10.00m, UnitaMisura.SiglaOre),
        ("Decespugliatore", TipoCosto.Orario, 5.00m, UnitaMisura.SiglaOre),
        ("Tagliasiepi", TipoCosto.Orario, 4.00m, UnitaMisura.SiglaOre),
        ("Motosega", TipoCosto.Orario, 5.00m, UnitaMisura.SiglaOre),
        ("Soffiatore", TipoCosto.Orario, 3.00m, UnitaMisura.SiglaOre),
        ("Cippatrice", TipoCosto.Orario, 25.00m, UnitaMisura.SiglaOre),
        ("Piattaforma aerea", TipoCosto.Orario, 30.00m, UnitaMisura.SiglaOre),
        ("Conferimento verde", TipoCosto.Unitario, 35.00m, "viaggio"),
        ("Terriccio", TipoCosto.Unitario, 8.00m, "sacco"),
    ];

    public async Task CreaAsync(int aziendaId, CancellationToken ct)
    {
        if (!await db.TipiAttivita.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
            db.TipiAttivita.AddRange(Attivita.Select((nome, i) => new TipoAttivita
            {
                AziendaId = aziendaId, Nome = nome, Ordine = (short)i,
            }));

        if (!await db.UnitaMisura.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
            db.UnitaMisura.AddRange(Unita.Select((u, i) => new UnitaMisura
            {
                AziendaId = aziendaId, Sigla = u.Sigla, Descrizione = u.Descrizione, Ordine = (short)i,
                Sistema = u.Sigla == UnitaMisura.SiglaOre,
            }));
        // Le attrezzature hanno bisogno degli Id delle unità.
        await db.SaveChangesAsync(ct);

        if (!await db.Attrezzature.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
        {
            var unita = await db.UnitaMisura.IgnoreQueryFilters().Where(x => x.AziendaId == aziendaId && x.Attivo)
                .ToDictionaryAsync(x => x.Sigla, x => x.Id, ct);
            db.Attrezzature.AddRange(Attrezzature.Where(a => unita.ContainsKey(a.Unita)).Select((a, i) => new Attrezzatura
            {
                AziendaId = aziendaId, Nome = a.Nome, TipoCosto = a.Tipo, Costo = a.Costo,
                UnitaMisuraId = unita[a.Unita], Ordine = (short)i,
            }));
            await db.SaveChangesAsync(ct);
        }
    }
}
