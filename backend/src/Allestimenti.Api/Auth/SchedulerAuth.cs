using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Allestimenti.Api.Auth;

/// <summary>
/// Autenticazione delle chiamate di Cloud Scheduler a /internal/*: token OIDC firmato da Google (non Firebase), con
/// audience = URL del servizio e email = service account configurato. Un token Firebase non passa: issuer diverso.
/// </summary>
public static class SchedulerAuth
{
    public const string Schema = "SchedulerOidc";
    public const string IssuerGoogle = "https://accounts.google.com";

    public static AuthenticationBuilder AddSchedulerOidc(this AuthenticationBuilder b, IConfiguration cfg)
        => b.AddJwtBearer(Schema, o =>
        {
            o.Authority = IssuerGoogle;
            o.MapInboundClaims = false;
            o.TokenValidationParameters.ValidIssuers = [IssuerGoogle, "accounts.google.com"];
            // Senza audience configurata nessun token è valido: gli endpoint interni restano chiusi.
            o.TokenValidationParameters.ValidAudience = cfg["Scheduler:Audience"] is { Length: > 0 } a ? a : null;
        });

    /// <summary>Solo il service account configurato, con email verificata (altrimenti 403).</summary>
    public static AuthorizationBuilder AddPolicyScheduler(this AuthorizationBuilder b, IConfiguration cfg)
        => b.AddPolicy(Policy.Scheduler, p => p
            .AddAuthenticationSchemes(Schema)
            .RequireAuthenticatedUser()
            .RequireAssertion(c =>
            {
                var atteso = cfg["Scheduler:ServiceAccount"];
                return !string.IsNullOrWhiteSpace(atteso)
                       && string.Equals(c.User.FindFirstValue("email"), atteso, StringComparison.OrdinalIgnoreCase)
                       && string.Equals(c.User.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
            }));
}
