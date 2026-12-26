using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Posta;
using Allestimenti.Infrastructure.Posta;

namespace Allestimenti.Tests;

public class CifraturaPostaTests
{
    private static CifraturaPosta Cifratura(string? chiave) => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [CifraturaPosta.Impostazione] = chiave }).Build());

    [Fact]
    public void Andata_e_ritorno_con_un_risultato_diverso_ogni_volta()
    {
        var c = Cifratura(AppFactory.ChiavePosta);
        var primo = c.Cifra("segreta àè 123");
        var secondo = c.Cifra("segreta àè 123");

        Assert.NotEqual(primo, secondo);
        Assert.DoesNotContain("segreta", Encoding.UTF8.GetString(primo));
        Assert.Equal("segreta àè 123", c.Decifra(primo));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("non-base64!")]
    [InlineData("dHJvcHBvIGNvcnRh")]
    public void Chiave_mancante_o_non_valida(string? chiave)
        => Assert.Throws<ErroreChiavePosta>(() => Cifratura(chiave).Cifra("x"));

    [Fact]
    public void Una_chiave_diversa_non_decifra()
    {
        var cifrato = Cifratura(AppFactory.ChiavePosta).Cifra("segreta");
        var altra = Convert.ToBase64String(new byte[32]);

        Assert.Throws<ErroreChiavePosta>(() => Cifratura(altra).Decifra(cifrato));
    }
}

public class InvioPostaSmtpTests
{
    /// <summary>Un server che saluta ma non offre STARTTLS.</summary>
    private static async Task RispondiSenzaTlsAsync(TcpListener ascolto)
    {
        using var client = await ascolto.AcceptTcpClientAsync();
        await using var rete = client.GetStream();
        using var lettore = new StreamReader(rete);
        await using var scrittore = new StreamWriter(rete) { NewLine = "\r\n", AutoFlush = true };
        await scrittore.WriteLineAsync("220 prova");
        while (await lettore.ReadLineAsync() is { } riga)
            await scrittore.WriteLineAsync(riga.StartsWith("EHLO") ? "250 prova" : "221 ciao");
    }

    private static Task InviaAsync(int porta) => new InvioPostaSmtp().InviaAsync(
        new ServerPosta("127.0.0.1", porta, "utente", "password-segreta"),
        new MessaggioPosta("a@test.it", null, "b@test.it", null, "Oggetto", "Testo"), default);

    [Fact]
    public async Task Senza_cifratura_non_si_spedisce()
    {
        using var ascolto = new TcpListener(IPAddress.Loopback, 0);
        ascolto.Start();
        var server = RispondiSenzaTlsAsync(ascolto);

        var errore = await Assert.ThrowsAsync<ErroreInvioPosta>(() => InviaAsync(((IPEndPoint)ascolto.LocalEndpoint).Port));

        Assert.Contains("connessione cifrata", errore.Message);
        Assert.DoesNotContain("password-segreta", errore.ToString());
        await server;
    }

    [Fact]
    public async Task Server_irraggiungibile_diventa_un_messaggio_leggibile()
    {
        var ascolto = new TcpListener(IPAddress.Loopback, 0);
        ascolto.Start();
        var porta = ((IPEndPoint)ascolto.LocalEndpoint).Port;
        ascolto.Stop();

        Assert.Contains("raggiungere", (await Assert.ThrowsAsync<ErroreInvioPosta>(() => InviaAsync(porta))).Message);
    }

    [Fact]
    public void Il_messaggio_porta_ccn_allegato_e_accenti()
    {
        var m = InvioPostaSmtp.Componi(new MessaggioPosta("officina@test.it", "Officina Rossi", "cliente@test.it",
            "copia@test.it", "Preventivo 1/2027 – città", "però", new AllegatoPosta("Preventivo 1-2027.pdf",
                [1, 2, 3], "application/pdf")));

        Assert.Equal("Preventivo 1/2027 – città", m.Subject);
        Assert.Equal("copia@test.it", m.Bcc.Mailboxes.Single().Address);
        var allegato = (MimeKit.MimePart)m.Attachments.Single();
        Assert.Equal(("Preventivo 1-2027.pdf", "application/pdf"), (allegato.FileName, allegato.ContentType.MimeType));
    }
}

[Collection("pg")]
public class PostaTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Impostazioni(int azienda, string percorso = "") => $"/api/v1/aziende/{azienda}/admin/impostazioni/posta{percorso}";
    private string P(string percorso = "") => Impostazioni(_d.AziendaA, percorso);
    private string G(string percorso = "") => $"/api/v1/aziende/{_d.AziendaA}/gestione/preventivi{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static object Configurazione(string? password = "password-segreta", string server = "smtp.gmail.com",
        int porta = 587, string utente = "officina@gmail.com", string? ccn = "archivio@test.it")
        => new { provider = "Gmail", server, porta, utente, mittente = "officina@gmail.com", nomeMittente = "Officina", ccn, password };

    private async Task ConfiguraAsync()
    {
        var r = await _d.AdminA().PutAsJsonAsync(P(), Configurazione());
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
    }

    private async Task<PreventivoDto> PreventivoAsync(string? email = "cliente@test.it", bool invia = true,
        string oggetto = "Allestimento città")
    {
        var cliente = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Rossi", Email = email, StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db => { db.Soggetti.Add(cliente); await db.SaveChangesAsync(); });
        var r = await _d.UfficioA().PostAsJsonAsync(G(), new
        {
            soggettoId = cliente.Id, oggetto, data = "2027-03-01",
            sezioni = new[] { new { righe = new[] { new { tipo = "Libera", descrizione = "Lavoro", quantita = 1, prezzoUnitario = 100 } } } },
        });
        var p = await Leggi<PreventivoDto>(r);
        if (!invia) return p;
        return await Leggi<PreventivoDto>(await _d.UfficioA().PostAsJsonAsync(G($"/{p.Id}/invia"), new { }));
    }

    private static object Email(string destinatario = "cliente@test.it", string oggetto = "Il preventivo", string testo = "Ecco")
        => new { destinatario, oggetto, testo };

    private Task<HttpResponseMessage> SpedisciAsync(int id, object? corpo = null)
        => _d.UfficioA().PostAsJsonAsync(G($"/{id}/email"), corpo ?? Email());

    private Task<int> InviiAsync() => _f.LeggiAsync(db => db.InviiPreventivo.CountAsync());

    // --- Database ---

    [Fact]
    public async Task Una_sola_configurazione_per_azienda_e_solo_le_porte_cifrate()
    {
        ImpostazioniPosta Nuova(int porta = 587) => new()
        {
            AziendaId = _d.AziendaA, Provider = ProviderPosta.Gmail, Server = "smtp.test.it", Porta = porta,
            Utente = "u", PasswordCifrata = [1], Mittente = "a@test.it",
        };
        async Task<string?> VincoloAsync(ImpostazioniPosta p)
        {
            var e = await Assert.ThrowsAsync<DbUpdateException>(() => _f.SeedAsync(async db =>
            {
                db.ImpostazioniPosta.Add(p);
                await db.SaveChangesAsync();
            }));
            return ((PostgresException)e.InnerException!).ConstraintName;
        }

        Assert.Equal("CK_ImpostazioniPosta_Porta", await VincoloAsync(Nuova(25)));
        await _f.SeedAsync(async db => { db.ImpostazioniPosta.Add(Nuova()); await db.SaveChangesAsync(); });
        Assert.Equal("IX_ImpostazioniPosta_AziendaId", await VincoloAsync(Nuova()));
    }

    // --- Impostazioni ---

    [Fact]
    public async Task La_password_si_salva_cifrata_e_non_torna_mai()
    {
        var admin = _d.AdminA();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.GetAsync(P())).StatusCode);

        var salvata = await admin.PutAsJsonAsync(P(), Configurazione());
        var riletta = await admin.GetAsync(P());

        foreach (var r in new[] { salvata, riletta })
        {
            var testo = await r.Content.ReadAsStringAsync();
            Assert.Contains("\"passwordImpostata\":true", testo);
            Assert.DoesNotContain("password-segreta", testo);
            Assert.DoesNotContain("passwordCifrata", testo);
        }
        var cifrata = await _f.LeggiAsync(db => db.ImpostazioniPosta.IgnoreQueryFilters().Select(x => x.PasswordCifrata).SingleAsync());
        Assert.DoesNotContain("password-segreta", Encoding.UTF8.GetString(cifrata));
    }

    [Fact]
    public async Task Password_vuota_invariata_ma_va_reinserita_se_cambiano_server_porta_o_utente()
    {
        var admin = _d.AdminA();
        // La prima volta è obbligatoria.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(P(), Configurazione(password: ""))).StatusCode);
        await ConfiguraAsync();

        var ccn = await admin.PutAsJsonAsync(P(), Configurazione(password: "", ccn: "altro@test.it"));
        Assert.Equal(HttpStatusCode.OK, ccn.StatusCode);

        foreach (var cambiata in new[]
        {
            Configurazione(password: null, server: "smtp.altro.it"),
            Configurazione(password: null, porta: 465),
            Configurazione(password: null, utente: "altro@gmail.com"),
        })
        {
            var r = await admin.PutAsJsonAsync(P(), cambiata);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Contains("password", await r.Content.ReadAsStringAsync());
        }

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync(P("/prova"), null)).StatusCode);
        var (server, messaggio) = Assert.Single(_f.Posta.Spedite);
        Assert.Equal(("smtp.gmail.com", 587, "password-segreta"), (server.Server, server.Porta, server.Password));
        Assert.Equal((_d.EmailAdminA, null), (messaggio.Destinatario, messaggio.Ccn));
    }

    [Theory]
    [InlineData(25, "smtp.gmail.com", "archivio@test.it")]
    [InlineData(587, "http://smtp", "archivio@test.it")]
    [InlineData(587, "smtp.gmail.com", "a@test.it, b@test.it")]
    public async Task Valori_non_validi_400(int porta, string server, string ccn)
        => Assert.Equal(HttpStatusCode.BadRequest,
            (await _d.AdminA().PutAsJsonAsync(P(), Configurazione(porta: porta, server: server, ccn: ccn))).StatusCode);

    [Fact]
    public async Task Solo_l_amministratore_della_propria_azienda()
    {
        await ConfiguraAsync();
        foreach (var c in new[] { _d.UfficioA(), _d.OperatoreA() })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(P())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync(P(), Configurazione())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync(P("/prova"), null)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(P())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().PutAsJsonAsync(P(), Configurazione())).StatusCode);
        // La sua è ancora vuota.
        Assert.Equal(HttpStatusCode.NoContent, (await _d.AdminB().GetAsync(Impostazioni(_d.AziendaB))).StatusCode);
    }

    [Fact]
    public async Task Prova_fallita_con_il_motivo_e_senza_configurazione_409()
    {
        Assert.Equal(HttpStatusCode.Conflict, (await _d.AdminA().PostAsync(P("/prova"), null)).StatusCode);
        await ConfiguraAsync();
        _f.Posta.Errore = "Utente o password rifiutati";

        var r = await _d.AdminA().PostAsync(P("/prova"), null);

        Assert.Equal(HttpStatusCode.BadGateway, r.StatusCode);
        var testo = await r.Content.ReadAsStringAsync();
        Assert.Contains("Utente o password rifiutati", testo);
        Assert.DoesNotContain("password-segreta", testo);
    }

    [Fact]
    public async Task Senza_chiave_di_cifratura_409()
    {
        await using var f = await AppFactory.CreaAsync(pg, senzaChiavePosta: true);
        var d = await f.CreaDueAziendeAsync();

        var r = await d.AdminA().PutAsJsonAsync(Impostazioni(d.AziendaA), Configurazione());

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("chiave di cifratura", await r.Content.ReadAsStringAsync());
    }

    // --- Invio del preventivo ---

    [Fact]
    public async Task La_proposta_ha_cliente_oggetto_e_testo()
    {
        var p = await PreventivoAsync();
        var prima = await Leggi<PropostaEmailDto>(await _d.UfficioA().GetAsync(G($"/{p.Id}/email")));
        Assert.Equal(("cliente@test.it", $"Preventivo {p.Numero}/2027 – Allestimento città", false),
            (prima.Destinatario, prima.Oggetto, prima.PostaConfigurata));
        Assert.Contains("in allegato il preventivo", prima.Testo);

        await ConfiguraAsync();
        var senzaEmail = await PreventivoAsync(email: null);
        var dopo = await Leggi<PropostaEmailDto>(await _d.UfficioA().GetAsync(G($"/{senzaEmail.Id}/email")));
        Assert.Equal(("", true), (dopo.Destinatario, dopo.PostaConfigurata));
    }

    [Fact]
    public async Task Parte_con_il_pdf_conservato_i_valori_scelti_e_il_ccn_e_resta_nello_storico()
    {
        await ConfiguraAsync();
        var p = await PreventivoAsync();
        var pdf = await (await _d.UfficioA().GetAsync(G($"/{p.Id}/pdf"))).Content.ReadAsByteArrayAsync();

        var r = await SpedisciAsync(p.Id, Email("altro@test.it", "Novità perché sì", "Testo cambiato"));

        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var invio = await Leggi<InvioPreventivoDto>(r);
        Assert.Equal(("altro@test.it", "Novità perché sì", "Nome Cognome"), (invio.Destinatario, invio.Oggetto, invio.InviatoDa));
        var m = Assert.Single(_f.Posta.Spedite).Messaggio;
        Assert.Equal(("altro@test.it", "archivio@test.it", "Novità perché sì", "Testo cambiato", "officina@gmail.com"),
            (m.Destinatario, m.Ccn, m.Oggetto, m.Testo, m.Mittente));
        Assert.Equal(pdf, m.Allegato!.Contenuto);
        Assert.Equal(($"Preventivo {p.Numero}-2027.pdf", "application/pdf"), (m.Allegato.Nome, m.Allegato.TipoContenuto));

        await SpedisciAsync(p.Id, Email(oggetto: "Secondo"));
        var scheda = await Leggi<PreventivoDto>(await _d.UfficioA().GetAsync(G($"/{p.Id}")));
        Assert.Equal(["Secondo", "Novità perché sì"], scheda.Invii!.Select(x => x.Oggetto));
        Assert.Equal(StatoPreventivo.Inviato, scheda.Stato);
    }

    [Fact]
    public async Task Bozza_posta_non_configurata_indirizzo_non_valido_ed_errore_del_server_non_registrano_nulla()
    {
        var bozza = await PreventivoAsync(invia: false);
        var p = await PreventivoAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await SpedisciAsync(p.Id)).StatusCode);

        await ConfiguraAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await SpedisciAsync(bozza.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _d.UfficioA().GetAsync(G($"/{bozza.Id}/email"))).StatusCode);
        foreach (var destinatario in new[] { "", "senza-chiocciola", "a@test.it;b@test.it" })
            Assert.Equal(HttpStatusCode.BadRequest, (await SpedisciAsync(p.Id, Email(destinatario))).StatusCode);

        _f.Posta.Errore = "Il server di posta non risponde.";
        var r = await SpedisciAsync(p.Id);
        Assert.Equal(HttpStatusCode.BadGateway, r.StatusCode);
        Assert.Contains("non risponde", await r.Content.ReadAsStringAsync());

        Assert.Empty(_f.Posta.Spedite);
        Assert.Equal(0, await InviiAsync());
    }

    [Fact]
    public async Task Altra_azienda_404_e_operatore_403()
    {
        await ConfiguraAsync();
        var p = await PreventivoAsync();
        await SpedisciAsync(p.Id);
        var b = $"/api/v1/aziende/{_d.AziendaB}/gestione/preventivi/{p.Id}";

        foreach (var r in new[]
        {
            await _d.AdminB().GetAsync(b), await _d.AdminB().GetAsync(b + "/email"),
            await _d.AdminB().PostAsJsonAsync(b + "/email", Email()), await _d.AdminB().PostAsJsonAsync(G($"/{p.Id}/email"), Email()),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            Assert.DoesNotContain("cliente@test.it", await r.Content.ReadAsStringAsync());
        }
        foreach (var r in new[]
        {
            await _d.OperatoreA().GetAsync(G($"/{p.Id}/email")),
            await _d.OperatoreA().PostAsJsonAsync(G($"/{p.Id}/email"), Email()), await _d.OperatoreA().GetAsync(G($"/{p.Id}")),
        })
            Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Single(_f.Posta.Spedite);
    }
}
