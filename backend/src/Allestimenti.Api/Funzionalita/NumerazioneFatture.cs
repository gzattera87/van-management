using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <param name="Modificabile">Falso dopo la prima emissione dell'anno.</param>
public record NumerazioneFattureDto(short Anno, int UltimoNumero, bool Modificabile);

public record NumerazioneFattureRequest(short Anno, int UltimoNumero);

/// <summary>L'ultimo numero usato altrove (Odoo), per continuare la numerazione.</summary>
public static class NumerazioneFattureEndpoints
{
    public static void MapNumerazioneFatture(this RouteGroupBuilder g)
    {
        g.MapGet("/numerazione-fatture", async (short? anno, AllestimentiDbContext db, TimeProvider clock,
            CancellationToken ct) => Results.Ok(await LeggiAsync(db, anno ?? (short)clock.GetUtcNow().Year, ct)));

        g.MapPut("/numerazione-fatture", async (NumerazioneFattureRequest req, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (req.Anno is < 2000 or > 2200) return Esiti.Campo("anno", "Anno non valido");
            if (req.UltimoNumero is < 0 or > 999_999) return Esiti.Campo("ultimoNumero", "Tra 0 e 999999");
            if (await db.Fatture.AnyAsync(f => f.Anno == req.Anno && f.Numero != null, ct))
                return Esiti.Conflitto("Dopo la prima emissione dell'anno l'ultimo numero non si cambia");
            var n = await db.Numeratori.FirstOrDefaultAsync(x => x.TipoDocumento == TipoDocumento.Fattura && x.Anno == req.Anno, ct);
            if (n is null) db.Numeratori.Add(new Numeratore { TipoDocumento = TipoDocumento.Fattura, Anno = req.Anno, Ultimo = req.UltimoNumero });
            else n.Ultimo = req.UltimoNumero;
            if (await db.SalvaOConflittoAsync("Numerazione modificata nel frattempo: riprova", ct) is { } conflitto) return conflitto;
            return Results.Ok(await LeggiAsync(db, req.Anno, ct));
        });
    }

    private static async Task<NumerazioneFattureDto> LeggiAsync(AllestimentiDbContext db, short anno, CancellationToken ct)
        => new(anno,
            await db.Numeratori.AsNoTracking().Where(x => x.TipoDocumento == TipoDocumento.Fattura && x.Anno == anno)
                .Select(x => x.Ultimo).FirstOrDefaultAsync(ct),
            !await db.Fatture.AnyAsync(f => f.Anno == anno && f.Numero != null, ct));
}
