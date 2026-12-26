using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Auth;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Pdf;
using Allestimenti.Domain.Posta;
using Allestimenti.Infrastructure.Archivio;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Pdf;
using Allestimenti.Infrastructure.Persistenza;
using Allestimenti.Infrastructure.Posta;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// --- Persistenza e contesto di richiesta ---
builder.Services.AddScoped<ContestoRichiesta>();
builder.Services.AddScoped<IAziendaCorrente>(sp => sp.GetRequiredService<ContestoRichiesta>());
builder.Services.AddScoped<IDipendenteCorrente>(sp => sp.GetRequiredService<ContestoRichiesta>());
builder.Services.AddScoped<IUtenteCorrente>(sp => sp.GetRequiredService<ContestoRichiesta>());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<AllestimentiDbContext>(o =>
    o.UseNpgsql(cfg.GetConnectionString("Allestimenti")));
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<CacheAccessi>();
builder.Services.AddScoped<IDatiInizialiAzienda, DatiInizialiAzienda>();
builder.Services.AddScoped<IVerificaUtilizzo, VerificaUtilizzo>();
builder.Services.AddScoped<IStatoPeriodo, StatoPeriodoDb>();
builder.Services.AddScoped<VerificaMeseService>();
builder.Services.AddScoped<ProspettoOreBuilder>();
builder.Services.AddNotifiche(cfg);
builder.Services.AddArchivioFile(cfg);
builder.Services.AddSingleton<IGeneratorePdf, GeneratorePdfQuestPdf>();
builder.Services.AddSingleton<CifraturaPosta>();
builder.Services.AddSingleton<IInvioPosta, InvioPostaSmtp>();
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
    .AddSchedulerOidc(cfg);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policy.Amministratore, p => p.RequireClaim(MembroAziendaMiddleware.ClaimRuolo, "Amministratore"))
    .AddPolicy(Policy.Gestione, p => p.RequireClaim(MembroAziendaMiddleware.ClaimRuolo, "Amministratore", "Ufficio"))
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

// Fuori da /api/v1: il calendario si legge senza accesso (il token nel link è il segreto); i promemoria li chiama
// solo Cloud Scheduler.
app.MapFeedCalendario();
app.MapGroup("/internal/promemoria").RequireAuthorization(Policy.Scheduler).MapPromemoriaInterni();

var api = app.MapGroup("/api/v1").RequireAuthorization();
api.MapGroup("/me").MapMe();
api.MapGroup("/inviti").RequireRateLimiting(InvitiEndpoints.PolicyLimite).MapInviti();
api.MapGroup("/piattaforma").RequireAuthorization(Policy.GestorePiattaforma).MapPiattaforma();

// Rotte di azienda, in tre gruppi per ruolo: le change successive aggiungono qui le loro feature.
var azienda = api.MapGroup("/aziende/{aziendaId:int}");
var gestione = azienda.MapGroup("/gestione").RequireAuthorization(Policy.Gestione);
var admin = azienda.MapGroup("/admin").RequireAuthorization(Policy.Amministratore);

// Tutti i ruoli.
azienda.MapContesto();
azienda.MapLogo();
azienda.MapGroup("/commesse").MapLavoriOfficina();
azienda.MapGroup("/commesse").MapMaterialiCommessa();
azienda.MapGroup("/articoli").MapRicercaArticoli();
azienda.MapGroup("/ore").MapOre();
azienda.MapGroup("/assenze").MapAssenze();
azienda.MapGroup("/agenda").MapAgenda();
azienda.MapGroup("/calendario").MapCalendario();
azienda.MapGroup("/dispositivi").MapDispositivi();
azienda.MapGroup("/preferenze").MapPreferenze();

// Amministratore e Ufficio.
gestione.MapContesto();
gestione.MapGroup("/dipendenti").MapNomiDipendenti();
gestione.MapGroup("/unita-misura").MapUnitaMisura();
gestione.MapGroup("/articoli").MapArticoli();
gestione.MapGroup("/articoli").MapFornitoriArticolo();
gestione.MapGroup("/articoli").MapDistinteArticolo();
gestione.MapGroup("/distinte").MapDistinte();
gestione.MapGroup("/soggetti").MapSoggetti();
gestione.MapGroup("/soggetti").MapVeicoliSoggetto();
gestione.MapGroup("/soggetti").MapCommesseSoggetto();
gestione.MapGroup("/veicoli").MapVeicoli();
gestione.MapGroup("/veicoli").MapCommesseVeicolo();
gestione.MapGroup("/preventivi").MapPreventivi();
gestione.MapGroup("/commesse").MapCommesse();
gestione.MapGroup("/commesse").MapFatturazioneCommessa();
gestione.MapGroup("/commesse").MapOreCommessa();
gestione.MapGroup("/commesse").MapConsuntivo();
gestione.MapGroup("/commesse").MapCostiCommessa();
gestione.MapGroup("/commesse").MapFascicoloCommessa();
gestione.MapGroup("/commesse").MapPesoCommessa();
gestione.MapGroup("/preventivi").MapPesoPreventivo();
gestione.MapGroup("/fascicoli").MapFascicoli();
gestione.MapGroup("/modelli-fascicolo").MapModelliFascicoloLettura();
gestione.MapCruscotto();
gestione.MapGroup("/assenze").MapAssenzeGestione();
gestione.MapGroup("/fatture").MapFatture();
gestione.MapGroup("/fatture-fornitori").MapFattureFornitore();
gestione.MapScadenzario();
gestione.MapGroup("/magazzino").MapMagazzino();
gestione.MapGroup("/acquisti").MapAcquisti();
gestione.MapGroup("/categorie-articolo").MapCategorieArticolo();
gestione.MapGroup("/listini").MapListini();
gestione.MapGroup("/tipi-lavorazione").MapTipiLavorazioneLettura();
gestione.MapGroup("/aliquote-iva").MapAliquoteIvaLettura();
gestione.MapGroup("/condizioni-pagamento").MapCondizioniPagamentoLettura();
gestione.MapGroup("/modalita-pagamento").MapModalitaPagamentoLettura();
gestione.MapGroup("/importazioni").MapImportazioni();
gestione.MapGroup("/pianificazione").MapPianificazione();
gestione.MapGroup("/pianificazione").MapSimulazione();

// Solo Amministratore.
admin.MapContesto();
admin.MapGroup("/commesse").MapConsuntivoAdmin();
admin.MapCruscottoAdmin();
admin.MapGroup("/dipendenti").MapDipendenti();
admin.MapGroup("/dipendenti").MapInvitoDipendente();
admin.MapGroup("/impostazioni").MapImpostazioni();
admin.MapGroup("/impostazioni").MapImpostazioniPosta();
admin.MapGroup("/impostazioni").MapSpazioFoto();
admin.MapGroup("/impostazioni").MapNumerazioneFatture();
admin.MapGroup("/tipi-lavorazione").MapTipiLavorazione();
admin.MapGroup("/ore").MapOreAdmin();
admin.MapGroup("/assenze").MapAssenzeAdmin();
admin.MapGroup("/periodi").MapPeriodi();
admin.MapGroup("/prospetto-ore").MapProspettoOre();
admin.MapGroup("/aliquote-iva").MapAliquoteIva();
admin.MapGroup("/condizioni-pagamento").MapCondizioniPagamento();
admin.MapGroup("/modalita-pagamento").MapModalitaPagamento();
admin.MapGroup("/modelli-fascicolo").MapModelliFascicolo();
admin.MapStipendi();
admin.MapGroup("/collaboratori").MapCollaboratori();
admin.MapPrevisioneConStipendi();

app.Run();

public partial class Program;
