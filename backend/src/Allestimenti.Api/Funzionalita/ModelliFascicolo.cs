using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Modelli di fascicolo: li leggono Amministratore e Ufficio, li modifica l'Amministratore.</summary>
public static class ModelliFascicoloEndpoints
{
    private const string Duplicato = "Esiste già un modello con questo nome";

    private static readonly Ordinamenti<ModelloFascicolo> Ordinamenti = new Ordinamenti<ModelloFascicolo>(x => x.Id)
        .Campo("nome", x => x.Nome);

    public static void MapModelliFascicoloLettura(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.ModelliFascicolo.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Nome)
                .PaginaAsync(p with { Ordina = p.Ordina ?? "nome" }, Ordinamenti, x => new ModelloElencoDto(x.Id, x.Nome,
                    x.Descrizione, x.Attivo, x.ConfermatoIl, x.Voci.Count), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await LeggiAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());
    }

    public static void MapModelliFascicolo(this RouteGroupBuilder g)
    {
        g.MapModelliFascicoloLettura();

        g.MapPost("/", (ModelloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, IAziendaCorrente azienda,
                TimeProvider clock, CancellationToken ct) =>
            SalvaAsync(new ModelloFascicolo(), req, db, ctx, azienda, clock, ct)).Valida<ModelloRequest>();

        g.MapPut("/{id:int}", async (int id, ModelloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
                IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct) =>
            await db.ModelliFascicolo.Include(m => m.Voci).FirstOrDefaultAsync(m => m.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, azienda, clock, ct)
                : Results.NotFound()).Valida<ModelloRequest>();

        // Un modello usato da un fascicolo si disattiva.
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            if (await db.ModelliFascicolo.FirstOrDefaultAsync(m => m.Id == id, ct) is not { } x) return Results.NotFound();
            if (await db.Fascicoli.AnyAsync(f => f.ModelloId == id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.ModelliFascicolo.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<ModelloDto?> LeggiAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        if (await db.ModelliFascicolo.AsNoTracking().Include(m => m.Voci).FirstOrDefaultAsync(m => m.Id == id, ct) is not { } x)
            return null;
        return new ModelloDto(x.Id, x.Nome, x.Descrizione, x.Attivo, x.ConfermatoIl,
            [.. x.Voci.OrderBy(v => v.Ordine).ThenBy(v => v.Id)
                .Select(v => new VoceModelloDto(v.Titolo, v.Obbligatoria, v.Descrizione, v.Riferimento))]);
    }

    private static async Task<IResult> SalvaAsync(ModelloFascicolo x, ModelloRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var nuovo = x.Id == 0;
        var nome = req.Nome.Trim();
        if (await db.ModelliFascicolo.AnyAsync(m => m.Id != x.Id && m.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(Duplicato);

        x.Nome = nome;
        x.Descrizione = CommesseEndpoints.Pulito(req.Descrizione);
        x.Attivo = req.Attivo ?? x.Attivo;
        if (req.Confermato == false) x.ConfermatoIl = null;
        else if (req.Confermato == true) x.ConfermatoIl ??= await db.OggiAsync(azienda.Id, clock, ct);
        x.Firma(ctx, nuovo);

        // Le voci si sostituiscono: i fascicoli ne hanno una copia propria.
        x.Voci.Clear();
        x.Voci.AddRange(req.Voci.Select((v, i) => new VoceModello
        {
            Titolo = v.Titolo.Trim(), Descrizione = CommesseEndpoints.Pulito(v.Descrizione), Obbligatoria = v.Obbligatoria,
            Riferimento = CommesseEndpoints.Pulito(v.Riferimento), Ordine = (short)i,
        }));
        if (nuovo) db.ModelliFascicolo.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        var salvato = await LeggiAsync(db, x.Id, ct);
        return nuovo ? Results.Created((string?)null, salvato) : Results.Ok(salvato);
    }
}
