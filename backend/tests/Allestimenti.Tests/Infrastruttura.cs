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
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Posta;
using Allestimenti.Infrastructure.Persistenza;
using Allestimenti.Infrastructure.Posta;
using Testcontainers.PostgreSql;

namespace Allestimenti.Tests;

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
    private readonly TimeProvider? _orologio;

    public string CartellaArchivio { get; } = Path.Combine(Path.GetTempPath(), "allestimenti-test-" + Guid.NewGuid().ToString("N"));

    /// <summary>Nessuna email parte davvero: qui si leggono quelle "spedite".</summary>
    public PostaFinta Posta { get; } = new();
    public static readonly string ChiavePosta = Convert.ToBase64String(Encoding.UTF8.GetBytes("chiave-di-prova-della-posta-32by"));
    private readonly bool _senzaChiavePosta;


    private AppFactory(string cs, string? bootstrapEmail, TimeProvider? orologio, bool senzaChiavePosta)
    {
        _connectionString = cs; _bootstrapEmail = bootstrapEmail; _orologio = orologio; _senzaChiavePosta = senzaChiavePosta;
    }

    /// <param name="orologio">Orologio dell'app (es. FakeTimeProvider); null = ora di sistema.</param>
    public static async Task<AppFactory> CreaAsync(PostgresFixture pg, string? bootstrapEmail = null, TimeProvider? orologio = null,
        bool senzaChiavePosta = false)
    {
        var f = new AppFactory(await pg.NuovoDatabaseAsync(), bootstrapEmail, orologio, senzaChiavePosta);
        await using var scope = f.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>().Database.MigrateAsync();
        return f;
    }

    /// <summary>Chiude le connessioni inattive del pool di questo database: con molti test resterebbero aperte fino a
    /// esaurire max_connections del container.</summary>
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await using var c = new NpgsqlConnection(_connectionString);
        NpgsqlConnection.ClearPool(c);
        if (Directory.Exists(CartellaArchivio)) Directory.Delete(CartellaArchivio, true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Allestimenti", _connectionString);
        builder.UseSetting("Firebase:ProjectId", ProjectId);
        builder.UseSetting("Cache:TtlSecondi", "0");
        builder.UseSetting("Archivio:Provider", "Locale");
        builder.UseSetting("Archivio:Cartella", CartellaArchivio);
        builder.UseSetting(CifraturaPosta.Impostazione, _senzaChiavePosta ? "" : ChiavePosta);
        if (_bootstrapEmail is not null) builder.UseSetting("Bootstrap:AdminEmail", _bootstrapEmail);
        builder.ConfigureServices(s =>
        {
            s.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
                {
                    o.Authority = null;
                    o.MetadataAddress = null!;
                    o.Configuration = new OpenIdConnectConfiguration();
                    o.TokenValidationParameters.IssuerSigningKey = Chiave;
                    o.TokenValidationParameters.ValidateIssuerSigningKey = true;
                    // Con l'orologio finto i token (firmati con l'ora reale) non devono scadere "nel passato".
                    if (_orologio is not null) o.TokenValidationParameters.ValidateLifetime = false;
                });
            s.RemoveAll<IInvioPosta>();
            s.AddSingleton<IInvioPosta>(Posta);
            if (_orologio is not null)
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton(_orologio);
            }
        });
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

    public async Task SeedAsync(Func<AllestimentiDbContext, Task> azione)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>();
        await azione(db);
    }

    public async Task<T> LeggiAsync<T>(Func<AllestimentiDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>());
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
                NuovoDipendente(a.Id, d.EmailUfficioA, RuoloDipendente.Ufficio),
                NuovoDipendente(b.Id, d.EmailAdminB, RuoloDipendente.Amministratore),
                NuovoDipendente(b.Id, d.EmailOperatoreB));
            // Come ogni azienda vera, hanno unità di misura, aliquote e lavorazioni iniziali.
            db.CondizioniPagamento.AddRange(DatiInizialiAzienda.NuoveCondizioni(a.Id)
                .Concat(DatiInizialiAzienda.NuoveCondizioni(b.Id)));
            db.ModalitaPagamento.AddRange(DatiInizialiAzienda.NuoveModalita(a.Id)
                .Concat(DatiInizialiAzienda.NuoveModalita(b.Id)));
            db.UnitaMisura.AddRange(DatiInizialiAzienda.Nuove(a.Id).Concat(DatiInizialiAzienda.Nuove(b.Id)));
            db.ModelliFascicolo.AddRange(DatiInizialiAzienda.NuoviModelliFascicolo(a.Id)
                .Concat(DatiInizialiAzienda.NuoviModelliFascicolo(b.Id)));
            var aliquoteA = DatiInizialiAzienda.NuoveAliquote(a.Id);
            var aliquoteB = DatiInizialiAzienda.NuoveAliquote(b.Id);
            db.AliquoteIva.AddRange(aliquoteA.Concat(aliquoteB));
            await db.SaveChangesAsync();
            db.TipiLavorazione.AddRange(DatiInizialiAzienda.NuoveLavorazioni(a.Id, aliquoteA[0].Id)
                .Concat(DatiInizialiAzienda.NuoveLavorazioni(b.Id, aliquoteB[0].Id)));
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
    public string EmailUfficioA { get; } = $"ufficio-a-{s}@test.it";
    public string EmailOperatoreB { get; } = $"op-b-{s}@test.it";
    public HttpClient AdminA() => f.Client("uid-" + EmailAdminA, EmailAdminA);
    public HttpClient OperatoreA() => f.Client("uid-" + EmailOperatoreA, EmailOperatoreA);
    public HttpClient UfficioA() => f.Client("uid-" + EmailUfficioA, EmailUfficioA);
    public HttpClient AdminB() => f.Client("uid-" + EmailAdminB, EmailAdminB);
    public HttpClient OperatoreB() => f.Client("uid-" + EmailOperatoreB, EmailOperatoreB);
}

public static class HttpClientExtensions
{
    public static Task<Allestimenti.Api.Funzionalita.MeDto?> MeAsync(this HttpClient c)
        => c.GetFromJsonAsync<Allestimenti.Api.Funzionalita.MeDto>("/api/v1/me");
}

public sealed class PostaFinta : IInvioPosta
{
    public List<(ServerPosta Server, MessaggioPosta Messaggio)> Spedite { get; } = [];
    /// <summary>Valorizzato: il server rifiuta con questo messaggio.</summary>
    public string? Errore { get; set; }

    public Task InviaAsync(ServerPosta server, MessaggioPosta messaggio, CancellationToken ct)
    {
        if (Errore is not null) throw new ErroreInvioPosta(Errore);
        Spedite.Add((server, messaggio));
        return Task.CompletedTask;
    }
}
