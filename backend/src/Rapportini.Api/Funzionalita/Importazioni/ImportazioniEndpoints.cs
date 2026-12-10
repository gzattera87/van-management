using Microsoft.AspNetCore.Mvc;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita.Importazioni;

/// <summary>/aziende/{aziendaId}/admin/importazioni/{anagrafica}/(modello|anteprima|conferma).</summary>
public static class ImportazioniEndpoints
{
    // Poco sopra il limite del file: una richiesta enorme è rifiutata (413) senza essere letta.
    public const long LimiteRichiesta = LettoreExcel.DimensioneMassima + 64 * 1024;

    public static void MapImportazioni(this RouteGroupBuilder g)
    {
        // Rotte letterali: un'anagrafica non prevista non corrisponde a nessuna rotta (404).
        Mappa(g, () => new TracciatoClienti());
        Mappa(g, () => new TracciatoDipendenti());
        Mappa(g, () => new TracciatoTipiAttivita());
        Mappa(g, () => new TracciatoUnitaMisura());
        Mappa(g, () => new TracciatoAttrezzature());
        Mappa(g, () => new TracciatoMezzi());
    }

    /// <param name="nuovo">Un tracciato per richiesta: quanto carica <see cref="IModello.PreparaAsync"/> è dell'azienda
    /// della rotta e non va condiviso.</param>
    private static void Mappa<T>(RouteGroupBuilder g, Func<ITracciato<T>> nuovo)
    {
        var s = g.MapGroup("/" + nuovo().Nome);

        async Task<ITracciato<T>> PreparatoAsync(RapportiniDbContext db, CancellationToken ct)
        {
            var t = nuovo();
            await t.PreparaAsync(db, ct);
            return t;
        }

        s.MapGet("/modello", async (RapportiniDbContext db, CancellationToken ct) =>
        {
            var t = await PreparatoAsync(db, ct);
            return Results.File(ModelloExcel.Genera(t), ModelloExcel.ContentType, ModelloExcel.NomeFile(t));
        });

        s.MapPost("/anteprima", async (IFormFile? file, RapportiniDbContext db, CancellationToken ct) =>
        {
            var t = await PreparatoAsync(db, ct);
            List<ElementoLetto<T>> elementi;
            try
            {
                elementi = await MotoreImportazione.LeggiAsync(t, file, ct);
            }
            catch (FileNonValidoException ex)
            {
                return Esiti.Campo("file", ex.Message);
            }
            return Results.Ok(MotoreImportazione.Stati(t, elementi, await t.ChiaviEsistentiAsync(db, ct)));
        })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(LimiteRichiesta));

        var validator = new ConfermaValidator<T>();
        s.MapPost("/conferma", async (ConfermaRequest<T> req, RapportiniDbContext db, ContestoRichiesta ctx,
            HttpContext http, CancellationToken ct) =>
        {
            var v = await validator.ValidateAsync(req, ct);
            if (!v.IsValid) return Esiti.Validazione(v);
            var t = await PreparatoAsync(db, ct);
            return await MotoreImportazione.ConfermaAsync(t,req.Elementi!, new ContestoImportazione(db, ctx, http.RequestServices), ct);
        });
    }
}
