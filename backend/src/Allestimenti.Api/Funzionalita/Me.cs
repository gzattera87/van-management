using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <param name="Collaboratore">Professionista a partita IVA: registra solo l'indisponibilità.</param>
public record AziendaMe(int Id, string RagioneSociale, int DipendenteId, string Ruolo, bool RegistraOre,
    string? LogoVersione, bool Collaboratore);
public record MeDto(int Id, string Email, string? NomeVisualizzato, bool GestorePiattaforma, List<AziendaMe> Aziende);

public static class MeEndpoints
{
    public static void MapMe(this RouteGroupBuilder g) => g.MapGet("/", async (
        AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
    {
        var utente = await db.Utenti.AsNoTracking().FirstAsync(u => u.Id == ctx.UtenteId, ct);
        var aziende = await db.Dipendenti.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.UtenteId == utente.Id && d.Attivo && d.Azienda!.Attiva)
            .OrderBy(d => d.Azienda!.RagioneSociale)
            .Select(d => new
            {
                d.AziendaId, d.Azienda!.RagioneSociale, d.Id, d.Ruolo, d.RegistraOre, d.Rapporto,
                // Solo la versione: l'immagine si scarica a parte.
                LogoVersione = db.LoghiAzienda.Where(l => l.AziendaId == d.AziendaId).Select(l => l.Versione).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return new MeDto(utente.Id, utente.Email, utente.NomeVisualizzato, utente.GestorePiattaforma,
            aziende.Select(a => new AziendaMe(a.AziendaId, a.RagioneSociale, a.Id, a.Ruolo.ToString(), a.RegistraOre,
                a.LogoVersione, a.Rapporto == RapportoPersona.Collaboratore)).ToList());
    });
}

public record ContestoDto(int AziendaId, int DipendenteId, string Ruolo, bool RegistraOre);

public static class ContestoEndpoints
{
    /// <summary>Ruolo dell'utente nell'azienda della rotta: serve all'app per ricaricare i permessi.</summary>
    public static void MapContesto(this RouteGroupBuilder g) => g.MapGet("/contesto", (ContestoRichiesta c)
        => new ContestoDto(c.AziendaId, c.DipendenteId, c.Ruolo.ToString(), c.RegistraOre));
}
