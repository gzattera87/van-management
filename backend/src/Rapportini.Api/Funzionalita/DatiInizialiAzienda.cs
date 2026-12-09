using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

/// <summary>
/// Attività e attrezzature di esempio per ogni nuova azienda (valori indicativi, l'amministratore li corregge).
/// Idempotente: non inserisce nulla in un catalogo già popolato.
/// Le aziende esistenti prima della migration Anagrafiche li ricevono dallo script della migration.
/// </summary>
public sealed class DatiInizialiAzienda(RapportiniDbContext db) : IDatiInizialiAzienda
{
    public static readonly string[] Attivita =
    [
        "Tosatura prato", "Potatura siepi", "Potatura alberi", "Pulizia aiuole", "Raccolta foglie",
        "Irrigazione", "Semina e trapianti", "Trattamenti", "Sopralluogo", "Progettazione",
    ];

    public static readonly (string Nome, TipoCosto Tipo, decimal Costo, string Unita)[] Attrezzature =
    [
        ("Tosaerba", TipoCosto.Orario, 4.00m, Attrezzatura.UnitaOraria),
        ("Trattorino rasaerba", TipoCosto.Orario, 10.00m, Attrezzatura.UnitaOraria),
        ("Decespugliatore", TipoCosto.Orario, 5.00m, Attrezzatura.UnitaOraria),
        ("Tagliasiepi", TipoCosto.Orario, 4.00m, Attrezzatura.UnitaOraria),
        ("Motosega", TipoCosto.Orario, 5.00m, Attrezzatura.UnitaOraria),
        ("Soffiatore", TipoCosto.Orario, 3.00m, Attrezzatura.UnitaOraria),
        ("Cippatrice", TipoCosto.Orario, 25.00m, Attrezzatura.UnitaOraria),
        ("Piattaforma aerea", TipoCosto.Orario, 30.00m, Attrezzatura.UnitaOraria),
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

        if (!await db.Attrezzature.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
            db.Attrezzature.AddRange(Attrezzature.Select((a, i) => new Attrezzatura
            {
                AziendaId = aziendaId, Nome = a.Nome, TipoCosto = a.Tipo, Costo = a.Costo,
                UnitaMisura = a.Unita, Ordine = (short)i,
            }));

        await db.SaveChangesAsync(ct);
    }
}
