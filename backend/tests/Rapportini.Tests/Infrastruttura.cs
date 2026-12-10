using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;
using Testcontainers.PostgreSql;

namespace Rapportini.Tests;

/// <summary>Un solo container PostgreSQL per tutti i test; ogni factory usa un database proprio.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _pg = new PostgreSqlBuilder("postgres:17-alpine").Build();
    public Task InitializeAsync() => _pg.StartAsync();
    public Task DisposeAsync() => _pg.DisposeAsync().AsTask();

    public async Task<string> NuovoDatabaseAsync()
    {
        var nome = "t_" + Guid.NewGuid().ToString("N");
        await using var c = new NpgsqlConnection(_pg.GetConnectionString());
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{nome}\"", c);
        await cmd.ExecuteNonQueryAsync();
        return new NpgsqlConnectionStringBuilder(_pg.GetConnectionString()) { Database = nome }.ToString();
    }
}

[CollectionDefinition("pg")]
public class PgCollection : ICollectionFixture<PostgresFixture>;

public sealed class AppFactory : WebApplicationFactory<Program>
{
    public const string ProjectId = "test-project";
    private static readonly SymmetricSecurityKey Chiave = new(Encoding.UTF8.GetBytes("chiave-di-test-molto-lunga-almeno-32-byte!!"));
    public const string SchedulerAudience = "https://rapportini-api-test.a.run.app";
    public const string SchedulerServiceAccount = "scheduler-invoker@test-project.iam.gserviceaccount.com";
    private readonly string _connectionString;
    private readonly string? _bootstrapEmail;
    private readonly TimeProvider? _orologio;

    /// <summary>FCM finto: registra i messaggi e simula i token non più registrati.</summary>
    public FcmFinto Fcm { get; } = new();

    private AppFactory(string cs, string? bootstrapEmail, TimeProvider? orologio)
    {
        _connectionString = cs; _bootstrapEmail = bootstrapEmail; _orologio = orologio;
    }

    /// <param name="orologio">Orologio dell'app (es. FakeTimeProvider); null = ora di sistema.</param>
    public static async Task<AppFactory> CreaAsync(PostgresFixture pg, string? bootstrapEmail = null, TimeProvider? orologio = null)
    {
        var f = new AppFactory(await pg.NuovoDatabaseAsync(), bootstrapEmail, orologio);
        await using var scope = f.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RapportiniDbContext>().Database.MigrateAsync();
        return f;
    }

    /// <summary>Chiude le connessioni inattive del pool di questo database: con molti test resterebbero aperte fino a
    /// esaurire max_connections del container.</summary>
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await using var c = new NpgsqlConnection(_connectionString);
        NpgsqlConnection.ClearPool(c);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Rapportini", _connectionString);
        builder.UseSetting("Firebase:ProjectId", ProjectId);
        builder.UseSetting("Cache:TtlSecondi", "0");
        builder.UseSetting("Geo:Provider", "Fake");
        if (_bootstrapEmail is not null) builder.UseSetting("Bootstrap:AdminEmail", _bootstrapEmail);
        builder.UseSetting("Scheduler:Audience", SchedulerAudience);
        builder.UseSetting("Scheduler:ServiceAccount", SchedulerServiceAccount);
        builder.ConfigureServices(s =>
        {
            // Firebase e Google OIDC firmati con la stessa chiave di test: li distinguono issuer e audience.
            foreach (var schema in new[] { JwtBearerDefaults.AuthenticationScheme, Rapportini.Api.Auth.SchedulerAuth.Schema })
                s.PostConfigure<JwtBearerOptions>(schema, o =>
                {
                    o.Authority = null;
                    o.MetadataAddress = null!;
                    o.Configuration = new OpenIdConnectConfiguration();
                    o.TokenValidationParameters.IssuerSigningKey = Chiave;
                    o.TokenValidationParameters.ValidateIssuerSigningKey = true;
                    // Con l'orologio finto i token (firmati con l'ora reale) non devono scadere "nel passato".
                    if (_orologio is not null) o.TokenValidationParameters.ValidateLifetime = false;
                });
            s.RemoveAll<Rapportini.Infrastructure.Notifiche.IClientFcm>();
            s.AddSingleton<Rapportini.Infrastructure.Notifiche.IClientFcm>(Fcm);
            if (_orologio is not null)
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton(_orologio);
            }
        });
    }

    /// <summary>Token OIDC "di Google" come quello di Cloud Scheduler.</summary>
    public static string TokenScheduler(string email = SchedulerServiceAccount, string audience = SchedulerAudience, bool verificata = true)
    {
        var jwt = new JwtSecurityToken(Rapportini.Api.Auth.SchedulerAuth.IssuerGoogle, audience,
            [new("email", email), new("email_verified", verificata ? "true" : "false", ClaimValueTypes.Boolean), new("sub", "1234567890")],
            DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddHours(1), new SigningCredentials(Chiave, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    public HttpClient ClientScheduler(string? token = null)
    {
        var c = CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token ?? TokenScheduler());
        return c;
    }

    public static string Token(string uid, string email, bool verificata = true, string? name = null,
        string audience = ProjectId, DateTime? scadenza = null)
    {
        var claims = new List<Claim>
        {
            new("user_id", uid), new("sub", uid), new("email", email),
            new("email_verified", verificata ? "true" : "false", ClaimValueTypes.Boolean),
        };
        if (name is not null) claims.Add(new("name", name));
        var jwt = new JwtSecurityToken($"https://securetoken.google.com/{ProjectId}", audience, claims,
            (scadenza ?? DateTime.UtcNow.AddHours(1)).AddHours(-2), scadenza ?? DateTime.UtcNow.AddHours(1),
            new SigningCredentials(Chiave, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    public HttpClient Client(string uid, string email, bool verificata = true, string? name = null)
    {
        var c = CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(uid, email, verificata, name));
        return c;
    }

    public async Task SeedAsync(Func<RapportiniDbContext, Task> azione)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RapportiniDbContext>();
        await azione(db);
    }

    public async Task<T> LeggiAsync<T>(Func<RapportiniDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<RapportiniDbContext>());
    }

    /// <summary>Id dell'unità di misura con quella sigla nell'azienda.</summary>
    public Task<int> UnitaIdAsync(int aziendaId, string sigla) => LeggiAsync(db => db.UnitaMisura.IgnoreQueryFilters()
        .Where(x => x.AziendaId == aziendaId && x.Sigla == sigla).Select(x => x.Id).SingleAsync());

    public static Dipendente NuovoDipendente(int aziendaId, string email, RuoloDipendente ruolo = RuoloDipendente.Operatore,
        bool attivo = true, int? utenteId = null) => new()
    {
        AziendaId = aziendaId, Email = email, Nome = "Nome", Cognome = "Cognome",
        Ruolo = ruolo, Attivo = attivo, UtenteId = utenteId,
    };

    /// <summary>Helper riusabile dalle change successive: due aziende isolate con un amministratore e un operatore ciascuna.</summary>
    public async Task<DueAziende> CreaDueAziendeAsync()
    {
        var s = Guid.NewGuid().ToString("N")[..8];
        var d = new DueAziende(this, s);
        await SeedAsync(async db =>
        {
            var a = new Azienda { RagioneSociale = "Azienda A " + s };
            var b = new Azienda { RagioneSociale = "Azienda B " + s };
            db.Aziende.AddRange(a, b);
            await db.SaveChangesAsync();
            d.AziendaA = a.Id; d.AziendaB = b.Id;
            db.Dipendenti.AddRange(
                NuovoDipendente(a.Id, d.EmailAdminA, RuoloDipendente.Amministratore),
                NuovoDipendente(a.Id, d.EmailOperatoreA),
                NuovoDipendente(b.Id, d.EmailAdminB, RuoloDipendente.Amministratore),
                NuovoDipendente(b.Id, d.EmailOperatoreB));
            // Come ogni azienda vera, hanno le unità di misura iniziali (senza attività e attrezzature di esempio).
            foreach (var azienda in new[] { a.Id, b.Id })
                db.UnitaMisura.AddRange(DatiInizialiAzienda.Unita.Select((u, i) => new UnitaMisura
                {
                    AziendaId = azienda, Sigla = u.Sigla, Descrizione = u.Descrizione, Ordine = (short)i,
                    Sistema = u.Sigla == UnitaMisura.SiglaOre,
                }));
            await db.SaveChangesAsync();
        });
        return d;
    }
}

public sealed class FcmFinto : Rapportini.Infrastructure.Notifiche.IClientFcm
{
    private readonly object _lock = new();
    private readonly List<Rapportini.Infrastructure.Notifiche.MessaggioPush> _inviati = [];
    /// <summary>Token a cui FCM risponde "non registrato".</summary>
    public HashSet<string> NonRegistrati { get; } = [];
    /// <summary>FCM irraggiungibile: ogni invio fallisce.</summary>
    public bool Guasto { get; set; }

    public List<Rapportini.Infrastructure.Notifiche.MessaggioPush> Inviati { get { lock (_lock) return [.. _inviati]; } }
    public List<Rapportini.Infrastructure.Notifiche.MessaggioPush> A(string token) => Inviati.Where(m => m.Token == token).ToList();
    public void Svuota() { lock (_lock) _inviati.Clear(); }

    public Task<IReadOnlyList<Rapportini.Infrastructure.Notifiche.EsitoInvio>> InviaAsync(
        IReadOnlyList<Rapportini.Infrastructure.Notifiche.MessaggioPush> messaggi, CancellationToken ct)
    {
        if (Guasto) throw new HttpRequestException("FCM non raggiungibile");
        var esiti = new List<Rapportini.Infrastructure.Notifiche.EsitoInvio>();
        lock (_lock)
            foreach (var m in messaggi)
            {
                if (NonRegistrati.Contains(m.Token)) esiti.Add(Rapportini.Infrastructure.Notifiche.EsitoInvio.TokenNonValido);
                else
                {
                    _inviati.Add(m);
                    esiti.Add(Rapportini.Infrastructure.Notifiche.EsitoInvio.Inviato);
                }
            }
        return Task.FromResult<IReadOnlyList<Rapportini.Infrastructure.Notifiche.EsitoInvio>>(esiti);
    }
}

public sealed class DueAziende(AppFactory f, string s)
{
    public int AziendaA { get; set; }
    public int AziendaB { get; set; }
    public string EmailAdminA { get; } = $"admin-a-{s}@test.it";
    public string EmailOperatoreA { get; } = $"op-a-{s}@test.it";
    public string EmailAdminB { get; } = $"admin-b-{s}@test.it";
    public string EmailOperatoreB { get; } = $"op-b-{s}@test.it";
    public HttpClient AdminA() => f.Client("uid-" + EmailAdminA, EmailAdminA);
    public HttpClient OperatoreA() => f.Client("uid-" + EmailOperatoreA, EmailOperatoreA);
    public HttpClient AdminB() => f.Client("uid-" + EmailAdminB, EmailAdminB);
    public HttpClient OperatoreB() => f.Client("uid-" + EmailOperatoreB, EmailOperatoreB);
}

public static class HttpClientExtensions
{
    public static Task<Rapportini.Api.Funzionalita.MeDto?> MeAsync(this HttpClient c)
        => c.GetFromJsonAsync<Rapportini.Api.Funzionalita.MeDto>("/api/v1/me");
}
