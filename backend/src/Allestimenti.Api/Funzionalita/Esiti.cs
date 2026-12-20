using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Risposte di errore comuni (ProblemDetails) con i nomi dei campi in camelCase come nel JSON.</summary>
public static class Esiti
{
    public static IResult Validazione(ValidationResult v) => Results.ValidationProblem(
        v.Errors.GroupBy(e => CamelCase(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));

    public static IResult Campo(string campo, string messaggio)
        => Results.ValidationProblem(new Dictionary<string, string[]> { [campo] = [messaggio] });

    public static IResult Conflitto(string titolo) => Results.Problem(statusCode: 409, title: titolo, type: "conflitto");

    private static string CamelCase(string nome)
        => string.Join('.', nome.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}

/// <summary>Valida con FluentValidation il primo argomento di tipo <typeparamref name="T"/> dell'endpoint.</summary>
public sealed class Valida<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        if (ctx.Arguments.OfType<T>().FirstOrDefault() is not { } arg)
            return Results.Problem(statusCode: 400, title: "Corpo della richiesta mancante");
        var v = await validator.ValidateAsync(arg, ctx.HttpContext.RequestAborted);
        return v.IsValid ? await next(ctx) : Esiti.Validazione(v);
    }
}

public static class ValidaExtensions
{
    public static RouteHandlerBuilder Valida<T>(this RouteHandlerBuilder b) => b.AddEndpointFilter<Valida<T>>();

    /// <summary>Importo non negativo con al più <paramref name="decimali"/> cifre decimali.</summary>
    public static IRuleBuilderOptions<T, decimal?> Importo<T>(this IRuleBuilder<T, decimal?> r, int cifre, int decimali)
        => r.GreaterThanOrEqualTo(0m).WithMessage("Non può essere negativo")
            .PrecisionScale(cifre, decimali, true).WithMessage($"Al massimo {decimali} decimali e {cifre - decimali} cifre intere");
}
