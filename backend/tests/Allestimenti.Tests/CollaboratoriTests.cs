using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Tests;

/// <summary>Base comune: Paolo Neri, collaboratore di "Neri Impianti". Oggi è mercoledì 10 marzo 2027, alle 18 a Roma.</summary>
public abstract class CollaboratoriBase(PostgresFixture pg) : IAsyncLifetime
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    protected static readonly DateOnly Oggi = new(2027, 3, 10);
    protected const string EmailPaolo = "paolo@test.it";
    protected readonly FakeTimeProvider Orologio = new(new DateTimeOffset(2027, 3, 10, 17, 0, 0, TimeSpan.Zero));
    protected AppFactory F = null!;
    protected DueAziende D = null!;
    protected HttpClient Admin = null!;
    protected HttpClient Ufficio = null!;
    protected int Fornitore, Paolo, Luca, Cliente, Lavorazione;
    private int _numero;

    public async Task InitializeAsync()
    {
        F = await AppFactory.CreaAsync(pg, orologio: Orologio);
        D = await F.CreaDueAziendeAsync();
        Admin = D.AdminA();
        Ufficio = D.UfficioA();
        Fornitore = await NuovoFornitoreAsync(D.AziendaA, "Neri Impianti");
        await F.SeedAsync(async db =>
        {
            var cliente = new Soggetto { AziendaId = D.AziendaA, Cognome = "Rossi", StatoCliente = StatoCliente.Cliente };
            db.Soggetti.Add(cliente);
            var paolo = AppFactory.NuovoDipendente(D.AziendaA, EmailPaolo);
            (paolo.Nome, paolo.Cognome, paolo.Rapporto, paolo.SoggettoId) = ("Paolo", "Neri", RapportoPersona.Collaboratore, Fornitore);
            db.Dipendenti.Add(paolo);
            var lav = await db.TipiLavorazione.IgnoreQueryFilters().Where(x => x.AziendaId == D.AziendaA).OrderBy(x => x.Ordine).FirstAsync();
            (lav.TariffaOraria, lav.CostoOrarioStandard) = (42m, 20m);
            await db.SaveChangesAsync();
            (Cliente, Paolo, Lavorazione) = (cliente.Id, paolo.Id, lav.Id);
            Luca = await db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == D.EmailOperatoreA).Select(x => x.Id).SingleAsync();
        });
    }

    public async Task DisposeAsync() => await F.DisposeAsync();

    protected string B(string p) => $"/api/v1/aziende/{D.AziendaA}/{p}";
    protected string A(string p) => B("admin/" + p);
    protected string G(string p) => B("gestione/" + p);
    protected HttpClient ClientPaolo() => F.Client("uid-paolo", EmailPaolo);

    protected static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        var testo = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {testo}");
        return JsonSerializer.Deserialize<T>(testo, Json)!;
    }

    /// <summary>Controlla lo stato e, per un 400, il campo; restituisce il corpo.</summary>
    protected static async Task<string> Atteso(HttpStatusCode stato, Task<HttpResponseMessage> richiesta, string? campo = null)
    {
        var r = await richiesta;
        var testo = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == stato, $"{(int)r.StatusCode} {testo}");
        if (campo is not null)
            Assert.True(JsonDocument.Parse(testo).RootElement.GetProperty("errors").TryGetProperty(campo, out _), testo);
        return testo;
    }

    protected Task<int> NuovoFornitoreAsync(int azienda, string nome, bool fornitore = true, bool attivo = true) => F.LeggiAsync(async db =>
    {
        var s = new Soggetto
        {
            AziendaId = azienda, Forma = FormaSoggetto.Azienda, Denominazione = nome, Fornitore = fornitore, Attivo = attivo,
            StatoCliente = fornitore ? null : StatoCliente.Cliente,
        };
        db.Soggetti.Add(s);
        await db.SaveChangesAsync();
        return s.Id;
    });

    protected Task SeedAsync(params object[] entita) => F.SeedAsync(async db =>
    {
        db.AddRange(entita);
        await db.SaveChangesAsync();
    });

    protected CostoDipendente Tariffa(int persona, decimal costo, DateOnly? dal = null)
        => new() { AziendaId = D.AziendaA, DipendenteId = persona, Dal = dal ?? new DateOnly(2027, 1, 1), CostoOrario = costo };

    protected RegistrazioneOre Ore(int persona, DateOnly data, int minuti, int? commessa = null) => new()
    {
        AziendaId = D.AziendaA, DipendenteId = persona, Data = data, Minuti = minuti, CommessaId = commessa,
        TipoLavorazioneId = commessa is null ? null : Lavorazione, Note = commessa is null ? "Riordino" : null,
    };

    protected async Task<(int Commessa, int Fase)> CommessaAsync(StatoCommessa stato = StatoCommessa.InLavorazione) => await F.LeggiAsync(async db =>
    {
        var c = new Commessa
        {
            AziendaId = D.AziendaA, Anno = 2027, Numero = ++_numero, Tipo = TipoCommessa.Intervento, SoggettoId = Cliente,
            Titolo = "Camper", Stato = stato, Fasi = [new FaseCommessa { Descrizione = "Impianto", MinutiPrevisti = 480 }],
        };
        db.Commesse.Add(c);
        await db.SaveChangesAsync();
        return (c.Id, c.Fasi[0].Id);
    });

    protected static object Corpo(decimal importo, int? collaboratore, string tipo = "LavorazioneEsterna", int? fornitore = null) => new
    {
        tipo, descrizione = "Impianto a corpo", data = Oggi, importo, fornitoreId = fornitore, collaboratoreId = collaboratore,
    };

    protected async Task<CostoCommessaDto> ACorpoAsync(int commessa, decimal importo = 600m, int? persona = null)
        => await Leggi<CostoCommessaDto>(await Ufficio.PostAsJsonAsync(G($"commesse/{commessa}/costi"), Corpo(importo, persona ?? Paolo)));

    protected Task<HttpResponseMessage> PeriodoAsync(string azione, int mese = 3)
        => Admin.PostAsJsonAsync(A($"periodi/2027/{mese}/{azione}"), new { confermaAnomalie = true, motivo = "Prova" });
}

[Collection("pg")]
public class CollaboratoriAnagraficaTests(PostgresFixture pg) : CollaboratoriBase(pg)
{
    private object Persona(string email, string? rapporto = "Collaboratore", int? soggetto = null, string ruolo = "Operatore",
        string nome = "Sara") => new { nome, cognome = "Neri", email, ruolo, registraOre = true, oreGiornata = 8, rapporto, soggettoId = soggetto };

    private Task<HttpResponseMessage> CreaAsync(object corpo, HttpClient? c = null) => (c ?? Admin).PostAsJsonAsync(A("dipendenti"), corpo);
    private Task<HttpResponseMessage> ModificaAsync(int id, object corpo) => Admin.PutAsJsonAsync(A($"dipendenti/{id}"), corpo);

    [Fact]
    public async Task La_migration_lascia_dipendenti_le_persone_esistenti()
    {
        await F.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Id == Paolo).ExecuteDeleteAsync());
        await F.SeedAsync(db => db.GetService<IMigrator>().MigrateAsync("PostaPreventivi"));
        await F.SeedAsync(db => db.Database.MigrateAsync());
        var righe = await F.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Select(x => new { x.Rapporto, x.SoggettoId }).ToListAsync());
        Assert.Equal(5, righe.Count);
        Assert.All(righe, r => Assert.Equal((RapportoPersona.Dipendente, null), (r.Rapporto, r.SoggettoId)));
    }

    [Fact]
    public async Task I_check_rifiutano_le_combinazioni_non_valide()
    {
        async Task Rifiutato(FormattableString sql, string vincolo)
        {
            var e = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => F.SeedAsync(db => db.Database.ExecuteSqlAsync(sql)));
            Assert.Equal(vincolo, e.ConstraintName);
        }
        const string Persona = "CK_Dipendenti_Collaboratore";
        await Rifiutato($"""UPDATE "Dipendenti" SET "SoggettoId" = NULL WHERE "Id" = {Paolo}""", Persona);
        await Rifiutato($"""UPDATE "Dipendenti" SET "Rapporto" = 1 WHERE "Id" = {Paolo}""", Persona);
        await Rifiutato($"""UPDATE "Dipendenti" SET "Ruolo" = 3 WHERE "Id" = {Paolo}""", Persona);
        await Rifiutato($"""UPDATE "Dipendenti" SET "Rapporto" = 2 WHERE "Id" = {Luca}""", Persona);

        var (commessa, _) = await CommessaAsync();
        var costo = (await ACorpoAsync(commessa)).Id;
        const string Costo = "CK_CostiCommessa_Collaboratore";
        await Rifiutato($"""UPDATE "CostiCommessa" SET "Tipo" = 2 WHERE "Id" = {costo}""", Costo);
        await Rifiutato($"""UPDATE "CostiCommessa" SET "FornitoreId" = NULL WHERE "Id" = {costo}""", Costo);
    }

    [Fact]
    public async Task Crea_filtra_e_mostra_il_fornitore()
    {
        var sara = await Leggi<DipendenteDto>(await CreaAsync(Persona("sara@test.it", soggetto: Fornitore)));
        Assert.Equal((RapportoPersona.Collaboratore, Fornitore, "Neri Impianti"), (sara.Rapporto, sara.SoggettoId, sara.Soggetto));
        var assunta = await Leggi<DipendenteDto>(await CreaAsync(Persona("assunta@test.it", rapporto: null)));
        Assert.Equal((RapportoPersona.Dipendente, null, null), (assunta.Rapporto, assunta.SoggettoId, assunta.Soggetto));

        var collaboratori = await Leggi<PaginaDto<DipendenteDto>>(await Admin.GetAsync(A("dipendenti?rapporto=Collaboratore")));
        Assert.Equal([Paolo, sara.Id], collaboratori.Elementi.Select(x => x.Id).Order());
        Assert.All(collaboratori.Elementi, x => Assert.Equal("Neri Impianti", x.Soggetto));
        var dipendenti = await Leggi<PaginaDto<DipendenteDto>>(await Admin.GetAsync(A("dipendenti?rapporto=Dipendente")));
        Assert.Equal(4, dipendenti.Totale);
        Assert.Equal(6, (await Leggi<PaginaDto<DipendenteDto>>(await Admin.GetAsync(A("dipendenti")))).Totale);

        var nomi = await Leggi<List<NomeDipendenteDto>>(await Ufficio.GetAsync(G("dipendenti/nomi")));
        Assert.Equal(RapportoPersona.Collaboratore, nomi.Single(n => n.Id == Paolo).Rapporto);
        Assert.Equal(RapportoPersona.Dipendente, nomi.Single(n => n.Id == Luca).Rapporto);
    }

    [Fact]
    public async Task Fornitore_e_ruolo_non_validi()
    {
        await Atteso(HttpStatusCode.BadRequest, CreaAsync(Persona("x@test.it")), "soggettoId");
        await Atteso(HttpStatusCode.BadRequest, CreaAsync(Persona("x@test.it", soggetto: Cliente)), "soggettoId");
        var spento = await NuovoFornitoreAsync(D.AziendaA, "Spento", attivo: false);
        await Atteso(HttpStatusCode.BadRequest, CreaAsync(Persona("x@test.it", soggetto: spento)), "soggettoId");
        var altrui = await NuovoFornitoreAsync(D.AziendaB, "Altrui");
        await Atteso(HttpStatusCode.BadRequest, CreaAsync(Persona("x@test.it", soggetto: altrui)), "soggettoId");
        foreach (var ruolo in new[] { "Ufficio", "Amministratore" })
            await Atteso(HttpStatusCode.BadRequest, CreaAsync(Persona("x@test.it", soggetto: Fornitore, ruolo: ruolo)), "ruolo");
        await Atteso(HttpStatusCode.BadRequest, ModificaAsync(Paolo, Persona(EmailPaolo, soggetto: Fornitore, ruolo: "Ufficio")), "ruolo");
        await Atteso(HttpStatusCode.BadRequest, ModificaAsync(Paolo, Persona(EmailPaolo)), "soggettoId");
    }

    [Fact]
    public async Task Senza_rapporto_la_modifica_lascia_quello_attuale()
    {
        // Anche con il fornitore nel frattempo disattivato.
        await F.SeedAsync(db => db.Soggetti.IgnoreQueryFilters().Where(x => x.Id == Fornitore)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Attivo, false)));
        var x = await Leggi<DipendenteDto>(await ModificaAsync(Paolo,
            new { nome = "Paolo", cognome = "Bianchi", email = EmailPaolo, ruolo = "Operatore", registraOre = true, oreGiornata = 6 }));
        Assert.Equal(("Bianchi", RapportoPersona.Collaboratore, Fornitore), (x.Cognome, x.Rapporto, x.SoggettoId));
    }

    [Fact]
    public async Task Permessi_e_altra_azienda()
    {
        foreach (var c in new[] { Ufficio, D.OperatoreA(), ClientPaolo() })
        {
            await Atteso(HttpStatusCode.Forbidden, CreaAsync(Persona("x@test.it", soggetto: Fornitore), c));
            await Atteso(HttpStatusCode.Forbidden, c.PutAsJsonAsync(A($"dipendenti/{Paolo}"), Persona(EmailPaolo, soggetto: Fornitore)));
            await Atteso(HttpStatusCode.Forbidden, c.GetAsync(A($"dipendenti/{Paolo}/costi")));
        }
        await Atteso(HttpStatusCode.NotFound, D.AdminB().GetAsync($"/api/v1/aziende/{D.AziendaB}/admin/dipendenti/{Paolo}"));
    }

    // --- Cambio di rapporto ---

    private object LucaCollaboratore() => Persona(D.EmailOperatoreA, soggetto: Fornitore, nome: "Luca");
    private object PaoloDipendente() => Persona(EmailPaolo, "Dipendente", Fornitore, nome: "Paolo");

    [Fact]
    public async Task La_correzione_con_ore_in_mesi_aperti_e_permessa()
    {
        await SeedAsync(Ore(Luca, Oggi, 60),
            new Assenza { AziendaId = D.AziendaA, DipendenteId = Luca, Data = Oggi, Tipo = TipoAssenza.Altro, Minuti = 60 });
        // Un mese chiuso in cui non ha registrato niente non conta.
        await SeedAsync(new PeriodoMensile { AziendaId = D.AziendaA, Anno = 2027, Mese = 2, Stato = StatoPeriodo.Chiuso });
        Assert.Equal(RapportoPersona.Collaboratore, (await Leggi<DipendenteDto>(await ModificaAsync(Luca, LucaCollaboratore()))).Rapporto);
        Assert.Equal(1, await F.LeggiAsync(db => db.RegistrazioniOre.IgnoreQueryFilters().CountAsync(r => r.DipendenteId == Luca)));

        var paolo = await Leggi<DipendenteDto>(await ModificaAsync(Paolo, PaoloDipendente()));
        Assert.Equal((RapportoPersona.Dipendente, null), (paolo.Rapporto, paolo.SoggettoId));
    }

    [Theory]
    [InlineData("compensi", "compensi mensili")]
    [InlineData("ore", "ore in un mese chiuso")]
    [InlineData("assenze", "assenze in un mese chiuso")]
    [InlineData("ferie", "ferie")]
    public async Task Verso_collaboratore_i_dati_consolidati_danno_409(string caso, string motivo)
    {
        var data = new DateOnly(2027, 2, 10);
        await SeedAsync(caso switch
        {
            "compensi" => new CompensoMensile { AziendaId = D.AziendaA, DipendenteId = Luca, Anno = 2027, Mese = 2, Tipo = TipoCompenso.Ordinario, Netto = 1m },
            "ore" => Ore(Luca, data, 60),
            "assenze" => new Assenza { AziendaId = D.AziendaA, DipendenteId = Luca, Data = data, Tipo = TipoAssenza.Altro, GiornataIntera = true },
            _ => (object)new Assenza { AziendaId = D.AziendaA, DipendenteId = Luca, Data = Oggi, Tipo = TipoAssenza.Ferie, GiornataIntera = true },
        });
        await SeedAsync(new PeriodoMensile { AziendaId = D.AziendaA, Anno = 2027, Mese = 2, Stato = StatoPeriodo.Chiuso });
        Assert.Contains(motivo, await Atteso(HttpStatusCode.Conflict, ModificaAsync(Luca, LucaCollaboratore())));
        // Il resto della scheda si modifica comunque.
        await Leggi<DipendenteDto>(await ModificaAsync(Luca, Persona(D.EmailOperatoreA, "Dipendente", nome: "Luca")));
    }

    [Fact]
    public async Task Verso_dipendente_un_compenso_a_corpo_da_409()
    {
        var (commessa, _) = await CommessaAsync();
        await ACorpoAsync(commessa);
        Assert.Contains("compensi a corpo", await Atteso(HttpStatusCode.Conflict, ModificaAsync(Paolo, PaoloDipendente())));
    }

    // --- Fornitore collegato ---

    [Fact]
    public async Task Il_fornitore_collegato_si_disattiva_e_resta_fornitore()
    {
        var url = G($"soggetti/{Fornitore}");
        var senzaRuolo = new { forma = "Azienda", denominazione = "Neri Impianti", statoCliente = "Cliente", fornitore = false };
        Assert.Contains("Paolo Neri", await Atteso(HttpStatusCode.Conflict, Ufficio.PutAsJsonAsync(url, senzaRuolo)));
        await Atteso(HttpStatusCode.OK, Ufficio.PutAsJsonAsync(url, new { forma = "Azienda", denominazione = "Neri Impianti Srl", fornitore = true }));

        Assert.Contains("disattivato", await Atteso(HttpStatusCode.OK, Ufficio.DeleteAsync(url)));
        var paolo = await Leggi<DipendenteDto>(await Admin.GetAsync(A($"dipendenti/{Paolo}")));
        Assert.Equal((Fornitore, "Neri Impianti Srl"), (paolo.SoggettoId, paolo.Soggetto));
    }
}

[Collection("pg")]
public class CollaboratoriPagheTests(PostgresFixture pg) : CollaboratoriBase(pg)
{
    // --- Stipendi ---

    [Fact]
    public async Task Fuori_dagli_stipendi()
    {
        await SeedAsync(Ore(Paolo, Oggi, 60));
        var tabella = await Leggi<StipendiMeseDto>(await Admin.GetAsync(A("stipendi?anno=2027&mese=3")));
        Assert.Equal(3, tabella.Righe.Count);
        Assert.DoesNotContain(tabella.Righe, r => r.DipendenteId == Paolo);
        await Atteso(HttpStatusCode.BadRequest, Admin.PutAsJsonAsync(A("stipendi/2027/3"),
            new StipendiMeseRequest([new(Paolo, TipoCompenso.Ordinario, 1000m)]), Json));
        await Atteso(HttpStatusCode.Conflict, Admin.GetAsync(A($"dipendenti/{Paolo}/costo-effettivo")));
        await Atteso(HttpStatusCode.OK, Admin.GetAsync(A($"dipendenti/{Luca}/costo-effettivo")));
    }

    // --- Prospetto ---

    private async Task<List<string>> ExcelAsync()
    {
        var r = await Admin.GetAsync(A("prospetto-ore/excel?anno=2027&mese=3"));
        using var wb = new ClosedXML.Excel.XLWorkbook(await r.Content.ReadAsStreamAsync());
        return [.. wb.Worksheets.First().CellsUsed().Select(c => $"{c.Address}={c.Value}")];
    }

    [Fact]
    public async Task Prospetto_a_parte_e_file_del_consulente_invariato()
    {
        await SeedAsync(Ore(Luca, new DateOnly(2027, 3, 2), 480));
        async Task<ProspettoOreDto> Prospetto() => await Leggi<ProspettoOreDto>(await Admin.GetAsync(A("prospetto-ore?anno=2027&mese=3")));
        var (prima, filePrima) = (await Prospetto(), await ExcelAsync());

        await SeedAsync([.. Enumerable.Range(1, 5).Select(g => Ore(Paolo, new DateOnly(2027, 3, g), 480))]);
        await SeedAsync(new Assenza { AziendaId = D.AziendaA, DipendenteId = Paolo, Data = Oggi, Tipo = TipoAssenza.Altro, GiornataIntera = true });
        var dopo = await Prospetto();
        var riga = Assert.Single(dopo.Collaboratori);
        Assert.Equal((Paolo, 2400, 2880), (riga.Id, riga.Totali.MinutiLavorati, riga.Totali.MinutiTotali));
        Assert.DoesNotContain(dopo.Dipendenti, x => x.Id == Paolo);
        Assert.Equal((prima.Totali.MinutiTotali, 480), (dopo.Totali.MinutiTotali, dopo.Totali.MinutiTotali));
        Assert.Equal(filePrima, await ExcelAsync());
    }

    // --- Assenze ---

    [Fact]
    public async Task Solo_indisponibilita()
    {
        var paolo = ClientPaolo();
        object Assenza(string tipo, int? persona = null) => new { dipendenteId = persona, dal = new DateOnly(2027, 3, 12), tipo, giornataIntera = true };
        foreach (var tipo in new[] { "Ferie", "Permesso", "Malattia", "Infortunio" })
        {
            await Atteso(HttpStatusCode.BadRequest, paolo.PostAsJsonAsync(B("assenze"), Assenza(tipo)), "tipo");
            await Atteso(HttpStatusCode.BadRequest, Admin.PostAsJsonAsync(A("assenze"), Assenza(tipo, Paolo)), "tipo");
        }
        var a = Assert.Single(await Leggi<List<AssenzaDto>>(await paolo.PostAsJsonAsync(B("assenze"), Assenza("Altro"))));
        await Atteso(HttpStatusCode.BadRequest, paolo.PutAsJsonAsync(B($"assenze/{a.Id}"), Assenza("Ferie")), "tipo");
        await Atteso(HttpStatusCode.BadRequest, Admin.PutAsJsonAsync(A($"assenze/{a.Id}"), Assenza("Ferie")), "tipo");
        var diLuca = Assert.Single(await Leggi<List<AssenzaDto>>(await Admin.PostAsJsonAsync(A("assenze"), Assenza("Ferie", Luca))));
        // Neppure spostando a lui le ferie di un dipendente.
        await Atteso(HttpStatusCode.BadRequest, Admin.PutAsJsonAsync(A($"assenze/{diLuca.Id}"), Assenza("Ferie", Paolo)), "tipo");

        var o = await Leggi<OccupazioneDto>(await Ufficio.GetAsync(G("pianificazione/occupazione?dal=2027-03-12&al=2027-03-12")));
        Assert.Equal(0, o.Giorni[0].Persone.Single(p => p.DipendenteId == Paolo).Capienza);
        Assert.True(o.Persone.Single(p => p.Id == Paolo).Collaboratore);
        Assert.False(o.Persone.Single(p => p.Id == Luca).Collaboratore);
        var visti = await Leggi<List<AssenzaPubblicaDto>>(await Ufficio.GetAsync(G($"assenze?dal=2027-03-12&al=2027-03-12&dipendenteId={Paolo}")));
        Assert.Equal("Assente", Assert.Single(visti).Stato);
    }

    // --- Promemoria e anomalie ---

    private LavoroPianificato Lavoro(int fase, DateOnly data, int? persona = null)
        => new() { AziendaId = D.AziendaA, FaseId = fase, DipendenteId = persona ?? Paolo, Data = data, Minuti = 240 };

    private async Task<int> PromemoriaAsync()
    {
        await using var scope = F.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<EsecuzionePromemoria>().GiornalieroAsync(default)).Notifiche;
    }

    private Task<DateOnly?> UltimoAsync(int persona) => F.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == persona)
        .Select(d => d.UltimoPromemoriaIl).SingleAsync());

    [Fact]
    public async Task Promemoria_solo_se_previsto()
    {
        // Il primo accesso collega gli account; si ricorda solo a loro due.
        await ClientPaolo().MeAsync();
        await D.OperatoreA().MeAsync();
        var (_, annullata) = await CommessaAsync(StatoCommessa.Annullata);
        var (_, fase) = await CommessaAsync();
        await SeedAsync(Lavoro(annullata, Oggi), Lavoro(fase, Oggi.AddDays(1)), Lavoro(fase, Oggi, Luca));
        Assert.Equal(1, await PromemoriaAsync());
        Assert.Equal((null, Oggi), (await UltimoAsync(Paolo), await UltimoAsync(Luca)));

        await SeedAsync(Lavoro(fase, Oggi));
        Assert.Equal(1, await PromemoriaAsync());
        Assert.Equal(Oggi, await UltimoAsync(Paolo));
        Assert.Equal(0, await PromemoriaAsync());
    }

    [Fact]
    public async Task Giorno_senza_ore_solo_se_previsto()
    {
        var (_, fase) = await CommessaAsync();
        await SeedAsync(Lavoro(fase, new DateOnly(2027, 3, 2)), Lavoro(fase, new DateOnly(2027, 3, 3)), Lavoro(fase, new DateOnly(2027, 3, 4)));
        await SeedAsync(Ore(Paolo, new DateOnly(2027, 3, 3), 60),
            new Assenza { AziendaId = D.AziendaA, DipendenteId = Paolo, Data = new DateOnly(2027, 3, 4), Tipo = TipoAssenza.Altro, GiornataIntera = true });
        var p = await Leggi<PeriodoDto>(await Admin.GetAsync(A("periodi/2027/3")));
        List<int> Giorni(int persona) => [.. p.Anomalie.Where(a => a.Tipo == TipoAnomalia.GiornoSenzaOre && a.DipendenteId == persona)
            .Select(a => a.Data!.Value.Day)];
        Assert.Equal([2], Giorni(Paolo));
        Assert.Equal([1, 2, 3, 4, 5, 8, 9], Giorni(Luca));
    }

    // --- Officina: niente importi ---

    [Fact]
    public async Task Me_e_officina_senza_importi()
    {
        var (commessa, fase) = await CommessaAsync();
        await SeedAsync(Tariffa(Paolo, 28.37m), Lavoro(fase, Oggi));
        await ACorpoAsync(commessa, 613.41m);
        var paolo = ClientPaolo();
        Assert.True((await paolo.MeAsync())!.Aziende.Single().Collaboratore);
        Assert.False((await D.OperatoreA().MeAsync())!.Aziende.Single().Collaboratore);

        var ore = await paolo.PostAsJsonAsync(B("ore"), new { data = Oggi, commessaId = commessa, minuti = 180 });
        Assert.Equal(HttpStatusCode.Created, ore.StatusCode);
        var testi = new List<string> { await ore.Content.ReadAsStringAsync() };
        foreach (var url in new[] { "/api/v1/me", B("contesto"), B("agenda"), B("ore"), B("ore/commesse"), B("assenze"), B("commesse"), B($"commesse/{commessa}") })
            testi.Add(await Atteso(HttpStatusCode.OK, paolo.GetAsync(url)));
        Assert.Contains("Impianto", testi[3]);
        foreach (var testo in testi)
            foreach (var vietata in new[] { "28.37", "613.41", "costo", "importo", "tariffa", "corpo" })
                Assert.DoesNotContain(vietata, testo, StringComparison.OrdinalIgnoreCase);
        await Atteso(HttpStatusCode.Forbidden, paolo.GetAsync(G($"commesse/{commessa}/costi")));
        await Atteso(HttpStatusCode.Forbidden, paolo.GetAsync(G($"commesse/{commessa}/consuntivo")));
    }
}

[Collection("pg")]
public class CollaboratoriCompensiTests(PostgresFixture pg) : CollaboratoriBase(pg)
{
    private async Task<ConsuntivoDto> ConsuntivoAsync(int commessa, bool reale = true)
        => await Leggi<ConsuntivoDto>(reale
            ? await Admin.GetAsync(A($"commesse/{commessa}/consuntivo"))
            : await Ufficio.GetAsync(G($"commesse/{commessa}/consuntivo")));

    // --- Costi di commessa ---

    [Fact]
    public async Task Il_fornitore_lo_mette_il_server()
    {
        var (commessa, _) = await CommessaAsync();
        var url = G($"commesse/{commessa}/costi");
        var altro = await NuovoFornitoreAsync(D.AziendaA, "Altro fornitore");
        var x = await Leggi<CostoCommessaDto>(await Ufficio.PostAsJsonAsync(url, Corpo(600m, Paolo, fornitore: altro)));
        Assert.Equal((Fornitore, "Neri Impianti", Paolo, "Paolo Neri"), (x.FornitoreId, x.Fornitore, x.CollaboratoreId, x.Collaboratore));

        await Atteso(HttpStatusCode.BadRequest, Ufficio.PostAsJsonAsync(url, Corpo(1m, Luca)), "collaboratoreId");
        var altrui = await F.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Email == D.EmailOperatoreB).Select(d => d.Id).SingleAsync());
        await Atteso(HttpStatusCode.BadRequest, Ufficio.PostAsJsonAsync(url, Corpo(1m, altrui)), "collaboratoreId");
        foreach (var tipo in new[] { "AcquistoDiretto", "Altro" })
            await Atteso(HttpStatusCode.BadRequest, Ufficio.PostAsJsonAsync(url, Corpo(1m, Paolo, tipo)), "collaboratoreId");
        await Atteso(HttpStatusCode.Forbidden, ClientPaolo().GetAsync(url));

        // Disattivato resta sui costi che lo hanno già, ma non se ne aggiungono.
        await Atteso(HttpStatusCode.NoContent, Admin.DeleteAsync(A($"dipendenti/{Paolo}")));
        await Atteso(HttpStatusCode.BadRequest, Ufficio.PostAsJsonAsync(url, Corpo(1m, Paolo)), "collaboratoreId");
        Assert.Equal(650m, (await Leggi<CostoCommessaDto>(await Ufficio.PutAsJsonAsync($"{url}/{x.Id}", Corpo(650m, Paolo)))).Importo);
        // Senza collaboratore torna un costo normale.
        var normale = await Leggi<CostoCommessaDto>(await Ufficio.PutAsJsonAsync($"{url}/{x.Id}", Corpo(650m, null, fornitore: altro)));
        Assert.Equal((altro, null), (normale.FornitoreId, normale.CollaboratoreId));
    }

    [Fact]
    public async Task Consuntivo_chiuso_blocca_i_compensi_a_corpo()
    {
        var (commessa, _) = await CommessaAsync(StatoCommessa.Consegnata);
        await SeedAsync(Tariffa(Paolo, 28m), Ore(Paolo, Oggi, 600, commessa));
        var x = await ACorpoAsync(commessa);
        var chiuso = await Leggi<ConsuntivoDto>(await Admin.PostAsJsonAsync(A($"commesse/{commessa}/consuntivo/chiudi"), new { conferma = true }));
        Assert.Equal((0m, 600m, 600), (chiuso.Effettivo.Manodopera, chiuso.Effettivo.Altro, chiuso.MinutiACorpo));
        var url = G($"commesse/{commessa}/costi");
        await Atteso(HttpStatusCode.Conflict, Ufficio.PostAsJsonAsync(url, Corpo(1m, Paolo)));
        await Atteso(HttpStatusCode.Conflict, Ufficio.PutAsJsonAsync($"{url}/{x.Id}", Corpo(1m, Paolo)));
        await Atteso(HttpStatusCode.Conflict, Ufficio.DeleteAsync($"{url}/{x.Id}"));
    }

    // --- Consuntivo ---

    [Fact]
    public async Task Nessun_doppio_conteggio()
    {
        var (commessa, _) = await CommessaAsync(StatoCommessa.Consegnata);
        var (altra, _) = await CommessaAsync();
        await F.SeedAsync(db => db.Commesse.IgnoreQueryFilters().Where(c => c.Id == commessa)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.ConsegnatoIl, Oggi)));
        await SeedAsync(Tariffa(Paolo, 28m), Tariffa(Luca, 24m), Ore(Paolo, Oggi, 600, commessa), Ore(Luca, Oggi, 60, commessa),
            Ore(Paolo, Oggi, 60, altra));
        Assert.Equal((304m, 0), ((await ConsuntivoAsync(commessa)).Effettivo.Manodopera, (await ConsuntivoAsync(commessa)).MinutiACorpo));

        var costo = await ACorpoAsync(commessa);
        // Resta solo l'ora di Luca: 24 € reali, 20 € standard.
        foreach (var (reale, manodopera) in new[] { (true, 24m), (false, 20m) })
        {
            var x = await ConsuntivoAsync(commessa, reale);
            Assert.Equal((manodopera, 600m, 660, 600, false),
                (x.Effettivo.Manodopera, x.Effettivo.Altro, x.Minuti, x.MinutiACorpo, x.Parziale));
        }
        Assert.Equal(28m, (await ConsuntivoAsync(altra)).Effettivo.Manodopera);

        // Il cruscotto dà lo stesso costo della scheda.
        var r = await Leggi<RisultatiDto>(await Admin.GetAsync(A("cruscotto?dal=2027-03-01&al=2027-03-31")));
        Assert.Equal(624m, Assert.Single(r.Commesse).Costo);

        await Atteso(HttpStatusCode.NoContent, Ufficio.DeleteAsync(G($"commesse/{commessa}/costi/{costo.Id}")));
        Assert.Equal((304m, 0m), ((await ConsuntivoAsync(commessa)).Effettivo.Manodopera, (await ConsuntivoAsync(commessa)).Effettivo.Altro));
    }

    [Fact]
    public async Task Con_il_mese_chiuso_il_corpo_vale_e_togliendolo_torna_la_tariffa_congelata()
    {
        var (commessa, _) = await CommessaAsync();
        await SeedAsync(Tariffa(Paolo, 28m), Ore(Paolo, new DateOnly(2027, 2, 10), 600, commessa));
        var costo = await ACorpoAsync(commessa);
        await Atteso(HttpStatusCode.OK, PeriodoAsync("avvia-verifica", 2));
        await Atteso(HttpStatusCode.OK, PeriodoAsync("chiudi", 2));
        await SeedAsync(Tariffa(Paolo, 50m, new DateOnly(2027, 2, 1)));
        Assert.Equal(0m, (await ConsuntivoAsync(commessa)).Effettivo.Manodopera);
        await Atteso(HttpStatusCode.NoContent, Ufficio.DeleteAsync(G($"commesse/{commessa}/costi/{costo.Id}")));
        Assert.Equal(280m, (await ConsuntivoAsync(commessa)).Effettivo.Manodopera);
    }

    [Fact]
    public async Task Fattura_a_consuntivo_senza_le_ore_a_corpo()
    {
        var (commessa, _) = await CommessaAsync();
        await SeedAsync(Ore(Paolo, Oggi, 600, commessa));
        Assert.Equal(420m, (await ConsuntivoAsync(commessa, false)).Ricavo);
        await ACorpoAsync(commessa);
        var x = await ConsuntivoAsync(commessa, false);
        Assert.Equal((600m, 600m, false), (x.Ricavo, x.Residuo, x.Parziale));

        var f = await Leggi<FatturaDto>(await Ufficio.PostAsJsonAsync(G($"commesse/{commessa}/fatture/consuntivo"), new { ricaricoEsterni = 10 }));
        Assert.Equal(660m, Assert.Single(f.Righe).Importo);
    }

    // --- Chiusura del mese ---

    [Fact]
    public async Task La_tariffa_non_serve_per_le_ore_a_corpo()
    {
        var (commessa, _) = await CommessaAsync();
        await SeedAsync(Ore(Paolo, new DateOnly(2027, 2, 10), 600, commessa));
        await Atteso(HttpStatusCode.OK, PeriodoAsync("avvia-verifica", 2));
        Assert.Contains("Paolo Neri", await Atteso(HttpStatusCode.Conflict, PeriodoAsync("chiudi", 2)));
        await ACorpoAsync(commessa);

        // Basta un'ora fuori dal corpo per richiederla di nuovo.
        var interna = Ore(Paolo, new DateOnly(2027, 2, 11), 60);
        await SeedAsync(interna);
        Assert.Contains("dal 11/02", await Atteso(HttpStatusCode.Conflict, PeriodoAsync("chiudi", 2)));
        await F.SeedAsync(db => db.RegistrazioniOre.IgnoreQueryFilters().Where(r => r.Id == interna.Id).ExecuteDeleteAsync());
        await Atteso(HttpStatusCode.OK, PeriodoAsync("chiudi", 2));
    }

    // --- Riepilogo ---

    private FatturaFornitore Fattura(decimal imponibile, DateOnly data, string tipo = "TD01") => new()
    {
        AziendaId = D.AziendaA, FornitoreId = Fornitore, TipoDocumento = tipo, Numero = Guid.NewGuid().ToString("N")[..8], Data = data,
        Imponibile = imponibile, Totale = imponibile,
    };

    private async Task<RigaRiepilogoDto> RigaAsync(string query = "")
        => Assert.Single((await Leggi<RiepilogoCollaboratoriDto>(await Admin.GetAsync(A("collaboratori/riepilogo" + query)))).Righe);

    [Fact]
    public async Task Riepilogo_esempio_del_design_e_nota_di_credito()
    {
        var (aOre, _) = await CommessaAsync();
        var (corpo, _) = await CommessaAsync();
        await SeedAsync(Tariffa(Paolo, 28m), Ore(Paolo, Oggi, 600, aOre), Ore(Paolo, Oggi.AddDays(-1), 120, corpo),
            // Fuori dal periodo predefinito.
            Ore(Paolo, new DateOnly(2026, 12, 30), 600, aOre), Fattura(500m, Oggi), Fattura(999m, new DateOnly(2026, 12, 31)));
        await ACorpoAsync(corpo);

        var x = await RigaAsync();
        Assert.Equal((Fornitore, "Neri Impianti", 280m, 600m), (x.SoggettoId, x.Fornitore, x.AOre, x.ACorpo));
        Assert.Equal((880m, 500m, 380m, false), (x.Maturato, x.Fatturato, x.Differenza, x.Parziale));
        Assert.Equal(new PersonaRiepilogoDto(Paolo, "Paolo Neri", 600, 120, 0), Assert.Single(x.Persone));

        await SeedAsync(Fattura(100m, Oggi, FatturaFornitore.NotaCredito));
        Assert.Equal((400m, 480m), ((await RigaAsync("?dal=2027-03&al=2027-03")).Fatturato, (await RigaAsync()).Differenza));
        Assert.Equal((0m, 0m), ((await RigaAsync("?dal=2027-01&al=2027-02")).Maturato, (await RigaAsync("?dal=2027-01&al=2027-02")).Fatturato));
    }

    [Fact]
    public async Task Riepilogo_con_due_persone_e_tariffa_mancante()
    {
        var sara = AppFactory.NuovoDipendente(D.AziendaA, "sara@test.it");
        (sara.Nome, sara.Cognome, sara.Rapporto, sara.SoggettoId) = ("Sara", "Neri", RapportoPersona.Collaboratore, Fornitore);
        await SeedAsync(sara);
        // Le attività interne contano; Sara non ha una tariffa.
        await SeedAsync(Tariffa(Paolo, 28m), Ore(Paolo, Oggi, 60), Ore(sara.Id, Oggi, 90));
        var x = await RigaAsync();
        Assert.Equal((28m, true), (x.Maturato, x.Parziale));
        Assert.Equal([(Paolo, 60, 0), (sara.Id, 90, 90)], x.Persone.Select(p => (p.DipendenteId, p.MinutiAOre, p.MinutiSenzaTariffa)));
    }

    [Fact]
    public async Task Riepilogo_intervallo_permessi_e_altra_azienda()
    {
        foreach (var q in new[] { "?dal=2026-01&al=2027-01", "?dal=2027-03&al=2027-02", "?dal=marzo&al=2027-03", "?dal=2027-01&al=2027-13" })
            await Atteso(HttpStatusCode.BadRequest, Admin.GetAsync(A("collaboratori/riepilogo" + q)));
        await Atteso(HttpStatusCode.OK, Admin.GetAsync(A("collaboratori/riepilogo?dal=2026-02&al=2027-01")));
        foreach (var c in new[] { Ufficio, D.OperatoreA(), ClientPaolo() })
            Assert.DoesNotContain("maturato", await Atteso(HttpStatusCode.Forbidden, c.GetAsync(A("collaboratori/riepilogo"))));
        await Atteso(HttpStatusCode.NotFound, D.AdminB().GetAsync(A("collaboratori/riepilogo")));
        var b = await Leggi<RiepilogoCollaboratoriDto>(await D.AdminB().GetAsync($"/api/v1/aziende/{D.AziendaB}/admin/collaboratori/riepilogo"));
        Assert.Empty(b.Righe);
        Assert.Equal(("2027-01", "2027-03"), (b.Dal, b.Al));
    }
}
