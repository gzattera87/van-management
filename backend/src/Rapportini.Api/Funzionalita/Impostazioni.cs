using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

public record ImpostazioniDto(string RagioneSociale, string? PartitaIva, decimal CostoKmPredefinito, decimal AliquotaIva,
    short ArrotondamentoMinuti, bool ContaAndataRitorno);

public sealed class ImpostazioniValidator : AbstractValidator<ImpostazioniDto>
{
    public ImpostazioniValidator()
    {
        RuleFor(x => x.RagioneSociale).NotEmpty().MaximumLength(120);
        RuleFor(x => x.PartitaIva).Matches(@"^\d{11}$").When(x => !string.IsNullOrWhiteSpace(x.PartitaIva))
            .WithMessage("La partita IVA ha 11 cifre");
        RuleFor(x => (decimal?)x.CostoKmPredefinito).Importo(6, 3).OverridePropertyName(nameof(ImpostazioniDto.CostoKmPredefinito));
        RuleFor(x => (decimal?)x.AliquotaIva).Importo(4, 2).OverridePropertyName(nameof(ImpostazioniDto.AliquotaIva));
        RuleFor(x => x.ArrotondamentoMinuti).Must(m => Azienda.ArrotondamentiAmmessi.Contains(m))
            .WithMessage($"Valori ammessi: {string.Join(", ", Azienda.ArrotondamentiAmmessi)} minuti");
    }
}

public static class ImpostazioniEndpoints
{
    public static void MapImpostazioni(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            Dto(await db.Aziende.AsNoTracking().FirstAsync(a => a.Id == ctx.AziendaId, ct)));

        g.MapPut("/", async (ImpostazioniDto req, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var a = await db.Aziende.FirstAsync(x => x.Id == ctx.AziendaId, ct);
            a.RagioneSociale = req.RagioneSociale.Trim();
            a.PartitaIva = string.IsNullOrWhiteSpace(req.PartitaIva) ? null : req.PartitaIva.Trim();
            a.CostoKmPredefinito = req.CostoKmPredefinito;
            a.AliquotaIva = req.AliquotaIva;
            a.ArrotondamentoMinuti = req.ArrotondamentoMinuti;
            a.ContaAndataRitorno = req.ContaAndataRitorno;
            await db.SaveChangesAsync(ct);
            return Dto(a);
        }).Valida<ImpostazioniDto>();
    }

    private static ImpostazioniDto Dto(Azienda a) => new(a.RagioneSociale, a.PartitaIva, a.CostoKmPredefinito,
        a.AliquotaIva, a.ArrotondamentoMinuti, a.ContaAndataRitorno);
}

// --- Cataloghi per l'inserimento: solo elementi attivi e nessun prezzo ---

public record CatalogoAttivita(int Id, string Nome);
public record CatalogoAttrezzatura(int Id, string Nome, TipoCosto TipoCosto, string UnitaMisura);
public record CatalogoMezzo(int Id, string Nome, string? Targa);
public record CataloghiDto(List<CatalogoAttivita> Attivita, List<CatalogoAttrezzatura> Attrezzature,
    List<CatalogoMezzo> Mezzi, int PassoMinuti);

public static class CataloghiEndpoints
{
    public static void MapCataloghi(this RouteGroupBuilder g) => g.MapGet("/cataloghi", async (HttpContext http,
        RapportiniDbContext db, ContestoRichiesta ctx, IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> json,
        CancellationToken ct) =>
    {
        var dto = new CataloghiDto(
            await db.TipiAttivita.AsNoTracking().Where(x => x.Attivo).OrderBy(x => x.Ordine).ThenBy(x => x.Nome)
                .Select(x => new CatalogoAttivita(x.Id, x.Nome)).ToListAsync(ct),
            await db.Attrezzature.AsNoTracking().Where(x => x.Attivo).OrderBy(x => x.Ordine).ThenBy(x => x.Nome)
                .Select(x => new CatalogoAttrezzatura(x.Id, x.Nome, x.TipoCosto, x.UnitaMisura)).ToListAsync(ct),
            await db.Mezzi.AsNoTracking().Where(x => x.Attivo).OrderBy(x => x.Nome)
                .Select(x => new CatalogoMezzo(x.Id, x.Nome, x.Targa)).ToListAsync(ct),
            await db.Aziende.Where(a => a.Id == ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct));

        var corpo = JsonSerializer.SerializeToUtf8Bytes(dto, json.Value.SerializerOptions);
        var etag = $"\"{Convert.ToHexString(SHA256.HashData(corpo))[..32]}\"";
        http.Response.Headers.ETag = etag;
        // Dati per utente autenticato: la cache (anche del service worker) deve sempre rivalidare.
        http.Response.Headers.CacheControl = "private, no-cache";

        var ifNoneMatch = http.Request.Headers.IfNoneMatch.ToString();
        if (ifNoneMatch.Split(',').Select(t => t.Trim().Replace("W/", "")).Any(t => t == etag || t == "*"))
            return Results.StatusCode(StatusCodes.Status304NotModified);
        return Results.Bytes(corpo, "application/json");
    });
}
