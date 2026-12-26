using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;
using Allestimenti.Domain.Contesto;
using Microsoft.EntityFrameworkCore;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Preventivi di variante: legati a una commessa, con quantità anche negative.</summary>
public static partial class PreventiviEndpoints
{
    /// <summary>Nuova bozza con cliente e veicolo della commessa.</summary>
    internal static async Task<IResult> CreaVarianteAsync(Commessa commessa, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var titolo = $"Variante: {commessa.Titolo}";
        var x = new Preventivo
        {
            SoggettoId = commessa.SoggettoId, VeicoloId = commessa.VeicoloId, CommessaId = commessa.Id,
            ListinoId = commessa.ListinoId,
            Oggetto = titolo.Length > 200 ? titolo[..200] : titolo, Data = oggi, ValidoFino = oggi.AddDays(GiorniValidita),
        };
        Ricalcola(x);
        // La variante segue l'accordo del preventivo principale.
        var (condizione, modalita) = await PagamentoProposto.VenditaAsync(db, commessa.SoggettoId, commessa.PreventivoId, ct);
        PagamentoProposto.Imposta(x, condizione);
        PagamentoProposto.Imposta(x, modalita);
        x.Firma(ctx, true);

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        await NumeraAsync(x, db, azienda.Id, ct);
        db.Preventivi.Add(x);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, x.Id, azienda.Id, clock, ct));
    }

    /// <summary>Una variante ha cliente e veicolo della sua commessa e le sole righe di quantità negativa ammesse.</summary>
    private static async Task<(Commessa? Commessa, IResult? Errore)> VincoliVarianteAsync(Preventivo x,
        PreventivoRequest req, AllestimentiDbContext db, CancellationToken ct)
    {
        if (x.CommessaId is not { } cid)
        {
            for (var i = 0; i < (req.Sezioni?.Count ?? 0); i++)
                for (var j = 0; j < req.Sezioni![i].Righe.Count; j++)
                    if (req.Sezioni[i].Righe[j].Quantita < 0)
                        return (null, Esiti.Campo($"sezioni[{i}].righe[{j}].quantita", "Non può essere negativo"));
            return (null, null);
        }
        var commessa = await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cid, ct);
        return commessa is null
            ? (null, Esiti.Campo("commessaId", "Commessa non valida"))
            : (commessa, null);
    }
}
