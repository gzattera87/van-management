using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Auth;
using Rapportini.Api.Funzionalita;
using Rapportini.Api.Funzionalita.Importazioni;
using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Contesto;
using Rapportini.Infrastructure.Calcolo;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// --- Persistenza e contesto di richiesta ---
builder.Services.AddScoped<ContestoRichiesta>();
builder.Services.AddScoped<IAziendaCorrente>(sp => sp.GetRequiredService<ContestoRichiesta>());
builder.Services.AddScoped<IDipendenteCorrente>(sp => sp.GetRequiredService<ContestoRichiesta>());
builder.Services.AddScoped<IUtenteCorrente>(sp => sp.GetRequiredService<ContestoRichiesta>());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<RapportiniDbContext>(o =>
    o.UseNpgsql(cfg.GetConnectionString("Rapportini")));
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<CacheAccessi>();
builder.Services.AddScoped<IDatiInizialiAzienda, DatiInizialiAzienda>();
builder.Services.AddScoped<IVerificaUtilizzo, VerificaUtilizzoInterventi>();
builder.Services.AddScoped<IStatoPeriodo, StatoPeriodoDb>();
builder.Services.AddScoped<ListinoProvider>();
builder.Services.AddSingleton<CalcolatoreImporti>();
builder.Services.AddScoped<ValidatoreIntervento>();
builder.Services.AddScoped<ValidatoreLavoro>();
builder.Services.AddScoped<ValidatoreLavoroDaFare>();
builder.Services.AddScoped<VerificaMeseService>();
builder.Services.AddScoped<ReportClienteBuilder>();
builder.Services.AddScoped<ProspettoOreBuilder>();
builder.Services.AddScoped<DashboardService>();
// Licenza Community: gratuita per imprese con fatturato annuo sotto 1 milione di dollari.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
builder.Services.AddServizioGeografico(cfg);
builder.Services.AddNotifiche(cfg);
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddValidatorsFromAssemblyContaining<NuovaAziendaValidator>();

// --- Autenticazione: JWT Firebase ---
var projectId = cfg["Firebase:ProjectId"] ?? "";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Authority = $"https://securetoken.google.com/{projectId}";
        o.MapInboundClaims = false;
        o.TokenValidationParameters.ValidIssuer = $"https://securetoken.google.com/{projectId}";
        o.TokenValidationParameters.ValidAudience = projectId;
    })
    // Cloud Scheduler → /internal/*: token OIDC di Google, schema separato.
    .AddSchedulerOidc(cfg);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policy.Amministratore, p => p.RequireClaim(MembroAziendaMiddleware.ClaimRuolo, "Amministratore"))
    .AddPolicy(Policy.GestorePiattaforma, p => p.RequireClaim(UtenteMiddleware.ClaimGestore, "true"))
    .AddPolicyScheduler(cfg);

// --- Errori e CORS ---
builder.Services.AddProblemDetails();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(LinkApp.OriginiAmmesse(cfg)).AllowAnyHeader().AllowAnyMethod()
        .WithExposedHeaders("ETag", "Content-Disposition")));
builder.Services.AddSingleton<LinkApp>();
builder.Services.AddLimiteInviti();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseMiddleware<UtenteMiddleware>();
app.UseMiddleware<MembroAziendaMiddleware>();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { stato = "ok" })).AllowAnonymous();

var api = app.MapGroup("/api/v1").RequireAuthorization();
api.MapGroup("/me").MapMe();
api.MapGroup("/dispositivi").MapDispositivi();
api.MapGroup("/inviti").RequireRateLimiting(InvitiEndpoints.PolicyLimite).MapInviti();
api.MapGroup("/piattaforma").RequireAuthorization(Policy.GestorePiattaforma).MapPiattaforma();

// Rotte di azienda: le change successive aggiungono qui le loro feature.
var azienda = api.MapGroup("/aziende/{aziendaId:int}");
var admin = azienda.MapGroup("/admin").RequireAuthorization(Policy.Amministratore);
azienda.MapContesto();
admin.MapContesto();
azienda.MapCataloghi();
azienda.MapLogo();
admin.MapGroup("/dipendenti").MapDipendenti();
admin.MapGroup("/tipi-attivita").MapTipiAttivita();
admin.MapGroup("/unita-misura").MapUnitaMisura();
admin.MapGroup("/attrezzature").MapAttrezzature();
admin.MapGroup("/mezzi").MapMezzi();
admin.MapGroup("/impostazioni").MapImpostazioni();
azienda.MapGroup("/clienti").MapClientiOperatore();
admin.MapGroup("/clienti").MapClienti();
admin.MapGroup("/clienti/{id:int}/canoni").MapCanoniCliente();
admin.MapGroup("/canoni").MapCanoni();
admin.MapGroup("/indirizzi").MapIndirizzi();
admin.MapGroup("/distanze").MapDistanze();
azienda.MapGroup("/interventi").MapInterventiOperatore();
admin.MapGroup("/interventi").MapInterventiAdmin();
azienda.MapGroup("/proposte").MapProposte();
azienda.MapGroup("/periodi").MapPeriodiOperatore();
admin.MapGroup("/periodi").MapPeriodi();
azienda.MapGroup("/assenze").MapAssenzeOperatore();
admin.MapGroup("/assenze").MapAssenzeAdmin();
admin.MapGroup("/prospetto-ore").MapProspettoOre();
admin.MapGroup("/dashboard").MapDashboard();
admin.MapGroup("/importazioni").MapImportazioni();
azienda.MapGroup("/preferenze").MapPreferenze();
admin.MapGroup("/lavori-pianificati").MapLavoriPianificati();
admin.MapGroup("/lavori-pianificati").MapSimulazionePianificazione();
admin.MapGroup("/lista-lavori").MapListaLavori();
azienda.MapGroup("/agenda").MapAgenda();
admin.MapGroup("/agenda").MapAgendaAdmin();
azienda.MapGroup("/calendario").MapCalendario();
admin.MapGroup("/dipendenti").MapRevocaCalendario();
admin.MapGroup("/dipendenti").MapInvitoDipendente();

// Endpoint interni: solo Cloud Scheduler (OIDC), fuori da /api e dai middleware dell'utente.
app.MapGroup("/internal/promemoria").RequireAuthorization(Policy.Scheduler).MapPromemoriaInterni();

// Feed iCalendar: i calendari non mandano header di autenticazione, il segreto è nell'URL (fuori da /api).
app.MapFeedCalendario();

app.Run();

public partial class Program;
