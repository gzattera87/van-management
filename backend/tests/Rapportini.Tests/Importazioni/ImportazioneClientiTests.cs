using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Api.Funzionalita.Importazioni;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Geo;
using static Rapportini.Tests.Importazioni.FileExcelDiProva;

namespace Rapportini.Tests.Importazioni;

[Collection("pg")]
public class ImportazioneClientiTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne =
    [
        "Nome", "Tipo", "Partita IVA", "Codice fiscale", "Codice SDI", "PEC", "Email", "Telefono", "Addebita trasferta",
        "Note", "Etichetta indirizzo", "Via", "CAP", "Comune", "Provincia", "Note accesso",
    ];

    // Partite IVA con carattere di controllo corretto.
    private const string PivaVerdi = "01234567897";
    private const string PivaAurora = "12345678903";

    private static object?[] Riga(string nome, string via, string? tipo = null, string? piva = null, string? addebita = null,
        string? etichetta = null, object? cap = null, string comune = "Trento", string provincia = "TN")
        => [nome, tipo, piva, null, null, null, null, null, addebita, null, etichetta, via, cap ?? "38122", comune, provincia, null];

    private FakeServizioGeografico Geo => _f.Services.GetRequiredService<FakeServizioGeografico>();

    [Fact]
    public async Task Due_righe_un_cliente_con_due_indirizzi_e_il_primo_predefinito()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiCliente>(d.AziendaA, "clienti", Crea(Colonne,
        [
            Riga("Condominio Aurora", "Via Roma 1", tipo: "condominio", piva: PivaAurora, etichetta: "Ingresso A"),
            Riga(" condominio aurora ", "Via Verdi 2", etichetta: "Ingresso B"),
            Riga("Mario Rossi", "Via Dante 3", cap: 1234, comune: "Aosta", provincia: "ao"),
        ]));

        Assert.Equal(2, a.Elementi.Count);
        var aurora = a.Elementi[0];
        Assert.Equal(StatoElemento.Valido, aurora.Stato);
        Assert.Equal([2, 3], aurora.Righe);
        Assert.Equal(TipoCliente.Condominio, aurora.Dati!.Tipo);
        Assert.Equal(2, aurora.Dati.Indirizzi.Count);
        // Predefiniti: Privato con addebito della trasferta.
        Assert.Equal((TipoCliente.Privato, true), (a.Elementi[1].Dati!.Tipo, a.Elementi[1].Dati!.AddebitaTrasferta));
        Assert.Equal("01234", a.Elementi[1].Dati!.Indirizzi[0].Cap);

        var chiamate = Geo.Chiamate;
        var r = await admin.ConfermaAsync(d.AziendaA, "clienti", a.Validi());
        Assert.Equal(2, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);
        // Nessuna geocodifica nella conferma: le distanze si calcolano dopo, a blocchi.
        Assert.Equal(chiamate, Geo.Chiamate);

        var clienti = await admin.GetFromJsonAsync<List<ClienteDto>>($"/api/v1/aziende/{d.AziendaA}/admin/clienti", Json);
        var c = clienti!.Single(x => x.Nome == "Condominio Aurora");
        Assert.False(c.DaVerificare);
        Assert.True(c.Attivo);
        Assert.Equal(PivaAurora, c.PartitaIva);
        Assert.Equal(2, c.Indirizzi.Count);
        Assert.Equal("Via Roma 1", c.Indirizzi.Single(i => i.Predefinito).Via);
        Assert.All(c.Indirizzi, i => Assert.Equal(StatoDistanza.DaCalcolare, i.StatoDistanza));
        Assert.Equal("AO", clienti!.Single(x => x.Nome == "Mario Rossi").Indirizzi[0].Provincia);

        var adminId = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == d.EmailAdminA).Select(x => x.Id).SingleAsync());
        Assert.Equal(adminId, await _f.LeggiAsync(db => db.Clienti.IgnoreQueryFilters().Where(x => x.Id == c.Id).Select(x => x.CreatoDaId).SingleAsync()));
    }

    [Fact]
    public async Task Dati_del_cliente_in_conflitto_e_indirizzo_mancante()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiCliente>(d.AziendaA, "clienti", Crea(Colonne,
        [
            Riga("Condominio Aurora", "Via Roma 1", piva: PivaAurora),
            Riga("Condominio Aurora", "Via Verdi 2", piva: PivaVerdi),
            ["Senza indirizzo", null, null, null, null, null, null, null, null, null, null, null, null, null, null, null],
        ]));
        Assert.Equal(StatoElemento.Errore, a.Elementi[0].Stato);
        Assert.Equal(["Riga 3: Dati del cliente diversi dalla riga 2"], a.Elementi[0].Errori);
        Assert.Equal(StatoElemento.Errore, a.Elementi[1].Stato);
        Assert.Contains("un cliente", Assert.Single(a.Elementi[1].Errori));
    }

    [Fact]
    public async Task Partita_iva_errata()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiCliente>(d.AziendaA, "clienti",
            Crea(Colonne, [Riga("Rossi", "Via Roma 1", piva: "12345678901")]));
        Assert.Contains(Assert.Single(a.Elementi).Errori, e => e.StartsWith("Riga 2: Partita IVA non valida"));
    }

    [Fact]
    public async Task Cliente_riconosciuto_dalla_partita_iva_anche_con_nome_diverso_o_disattivato()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.Clienti.AddRange(
                new Cliente { AziendaId = d.AziendaA, Nome = "Verdi srl", PartitaIva = PivaVerdi },
                new Cliente { AziendaId = d.AziendaA, Nome = "Bianchi Àngelo", Attivo = false });
            await db.SaveChangesAsync();
        });
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiCliente>(d.AziendaA, "clienti", Crea(Colonne,
            [Riga("Verdi S.r.l.", "Via Nuova 9", piva: PivaVerdi), Riga("bianchi angelo", "Via Po 1"), Riga("Neri", "Via Po 2")]));
        Assert.Equal([StatoElemento.GiaPresente, StatoElemento.GiaPresente, StatoElemento.Valido], a.Elementi.Select(e => e.Stato));

        await admin.ConfermaAsync(d.AziendaA, "clienti", a.Validi());
        Assert.Equal(0, await _f.LeggiAsync(db => db.IndirizziClienti.IgnoreQueryFilters().CountAsync(i => i.Cliente!.Nome == "Verdi srl")));
    }

    [Fact]
    public async Task I_log_non_contengono_i_valori_delle_celle()
    {
        var d = await _f.CreaDueAziendeAsync();
        var log = new LogDiProva();
        await using var f = _f.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(log)));
        var admin = f.CreateClient();
        admin.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AppFactory.Token("uid-" + d.EmailAdminA, d.EmailAdminA));

        var file = Crea(Colonne, [Riga("Segretissimo Cliente", "Via Riservata 77", piva: PivaVerdi)]);
        var r = await admin.AnteprimaAsync(d.AziendaA, "clienti", file);
        var a = (await r.Content.ReadFromJsonAsync<AnteprimaDto<DatiCliente>>(Json))!;
        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "clienti", a.Validi())).StatusCode);

        Assert.NotEmpty(log.Messaggi);
        Assert.DoesNotContain(log.Messaggi, m => m.Contains("Segretissimo") || m.Contains("Riservata") || m.Contains(PivaVerdi));
    }

    private sealed class LogDiProva : ILoggerProvider
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _messaggi = new();
        public IReadOnlyCollection<string> Messaggi => _messaggi;
        public ILogger CreateLogger(string categoria) => new Logger(_messaggi);
        public void Dispose() { }

        private sealed class Logger(System.Collections.Concurrent.ConcurrentQueue<string> coda) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel livello) => true;
            public void Log<TState>(LogLevel livello, EventId id, TState stato, Exception? ex, Func<TState, Exception?, string> formatta)
                => coda.Enqueue(formatta(stato, ex) + ex);
        }
    }
}
