using System.Linq.Expressions;
using Allestimenti.Infrastructure.Persistenza;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Query comune degli elenchi di gestione: <c>?q=&amp;ordina=campo|-campo&amp;pagina=1&amp;dimensione=50&amp;attivi=true</c>.</summary>
/// <param name="Attivi">Predefinito true: solo gli elementi attivi; false include anche i disattivati.</param>
public sealed record ParametriElenco(
    [FromQuery] string? Q, [FromQuery] string? Ordina, [FromQuery] int? Pagina, [FromQuery] int? Dimensione,
    [FromQuery] bool? Attivi)
{
    public const int DimensionePredefinita = 50;
    public const int DimensioneMassima = 200;

    public bool SoloAttivi => Attivi ?? true;
}

public sealed record PaginaDto<T>(List<T> Elementi, int Totale);

/// <summary>Campi di ordinamento di un elenco: lista chiusa, il primo è il predefinito.</summary>
public sealed class Ordinamenti<T>
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> _campi = new(StringComparer.Ordinal);
    private readonly Func<IOrderedQueryable<T>, IOrderedQueryable<T>> _spareggio;
    private string? _predefinito;

    /// <param name="spareggio">Chiave univoca in coda a ogni ordinamento, perché le pagine siano stabili.</param>
    public Ordinamenti(Expression<Func<T, int>> spareggio) => _spareggio = q => q.ThenBy(spareggio);

    public Ordinamenti<T> Campo<TChiave>(string nome, Expression<Func<T, TChiave>> chiave,
        Expression<Func<T, string>>? poi = null)
    {
        _predefinito ??= nome;
        _campi[nome] = (q, desc) =>
        {
            var ordinata = desc ? q.OrderByDescending(chiave) : q.OrderBy(chiave);
            if (poi is null) return ordinata;
            return desc ? ordinata.ThenByDescending(poi) : ordinata.ThenBy(poi);
        };
        return this;
    }

    /// <summary>Null se il campo richiesto non è ammesso.</summary>
    public IQueryable<T>? Applica(IQueryable<T> query, string? ordina)
    {
        var richiesto = string.IsNullOrWhiteSpace(ordina) ? _predefinito! : ordina.Trim();
        var desc = richiesto.StartsWith('-');
        return _campi.TryGetValue(desc ? richiesto[1..] : richiesto, out var campo)
            ? _spareggio(campo(query, desc))
            : null;
    }
}

public static class Elenchi
{
    /// <summary>
    /// Tiene le righe in cui almeno uno dei campi contiene il testo, senza distinguere maiuscole e accenti.
    /// </summary>
    public static IQueryable<T> Cerca<T>(this IQueryable<T> query, string? testo, params Expression<Func<T, string?>>[] campi)
        => query.CercaOAnche(testo, null, campi);

    /// <param name="oppure">Condizione in alternativa sui dati collegati; riceve il modello LIKE del testo cercato.</param>
    public static IQueryable<T> CercaOAnche<T>(this IQueryable<T> query, string? testo,
        Func<string, Expression<Func<T, bool>>>? oppure, params Expression<Func<T, string?>>[] campi)
    {
        if (string.IsNullOrWhiteSpace(testo)) return query;
        // I caratteri jolly di LIKE nel testo cercato valgono per sé stessi.
        var modello = "%" + testo.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";

        var riga = Expression.Parameter(typeof(T), "x");
        Expression? condizione = null;
        foreach (var campo in campi)
        {
            Expression<Func<string?, bool>> contiene = v =>
                EF.Functions.ILike(AllestimentiDbContext.SenzaAccenti(v ?? ""), AllestimentiDbContext.SenzaAccenti(modello), @"\");
            var corpo = new Sostituisci(contiene.Parameters[0], new Sostituisci(campo.Parameters[0], riga).Visit(campo.Body))
                .Visit(contiene.Body);
            condizione = condizione is null ? corpo : Expression.OrElse(condizione, corpo);
        }
        if (oppure?.Invoke(modello) is { } altra)
        {
            var corpo = new Sostituisci(altra.Parameters[0], riga).Visit(altra.Body);
            condizione = condizione is null ? corpo : Expression.OrElse(condizione, corpo);
        }
        return condizione is null ? query : query.Where(Expression.Lambda<Func<T, bool>>(condizione, riga));
    }

    /// <summary>Ordina, conta e taglia la pagina richiesta; un ordinamento non ammesso risponde 400.</summary>
    public static async Task<IResult> PaginaAsync<T, TDto>(this IQueryable<T> filtrata, ParametriElenco p,
        Ordinamenti<T> ordinamenti, Expression<Func<T, TDto>> dto, CancellationToken ct)
    {
        if (ordinamenti.Applica(filtrata, p.Ordina) is not { } ordinata)
            return Esiti.Campo("ordina", "Ordinamento non ammesso");

        var dimensione = Math.Clamp(p.Dimensione ?? ParametriElenco.DimensionePredefinita, 1, ParametriElenco.DimensioneMassima);
        var salta = (long)(Math.Max(p.Pagina ?? 1, 1) - 1) * dimensione;
        var totale = await filtrata.CountAsync(ct);
        var elementi = salta >= totale ? [] : await ordinata.Skip((int)salta).Take(dimensione).Select(dto).ToListAsync(ct);
        return Results.Ok(new PaginaDto<TDto>(elementi, totale));
    }

    private sealed class Sostituisci(ParameterExpression da, Expression a) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == da ? a : node;
    }
}
