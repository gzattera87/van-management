using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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
    private readonly string _connectionString;
    private readonly string? _bootstrapEmail;

    private AppFactory(string cs, string? bootstrapEmail) { _connectionString = cs; _bootstrapEmail = bootstrapEmail; }

    public static async Task<AppFactory> CreaAsync(PostgresFixture pg, string? bootstrapEmail = null)
    {
        var f = new AppFactory(await pg.NuovoDatabaseAsync(), bootstrapEmail);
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
        builder.ConfigureServices(s => s.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
        {
            o.Authority = null;
            o.MetadataAddress = null!;
            o.Configuration = new OpenIdConnectConfiguration();
            o.TokenValidationParameters.IssuerSigningKey = Chiave;
            o.TokenValidationParameters.ValidateIssuerSigningKey = true;
        }));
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
            await db.SaveChangesAsync();
        });
        return d;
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
