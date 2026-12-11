using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>
/// Azienda A con Luca (operatore), Marco, un dipendente senza ore, uno disattivato, due clienti e un tipo di attività;
/// l'amministratore non registra ore. Azienda B con le sue anagrafiche.
/// </summary>
public sealed record ScenarioListaLavori(AppFactory F, DueAziende D, int AziendaA, int AziendaB, HttpClient Admin,
    HttpClient AdminB, HttpClient Luca, int LucaId, int MarcoId, int SenzaOreId, int DisattivatoId, int CollegaBId,
    int Potatura, int Cliente, int Villa, int Condominio, int CondominioInd, int ClienteB, int IndirizzoB, int AttivitaB)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static string Url(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    public string A(string percorso) => Url(AziendaA, percorso);
    public static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    public static async Task<T> Creato<T>(HttpClient c, string url, object corpo)
    {
        var r = await c.PostAsJsonAsync(url, corpo, Json);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<T>(r);
    }

    public static async Task Rifiutata(HttpResponseMessage r, string campo)
    {
        Assert.True(r.StatusCode == HttpStatusCode.BadRequest, await r.Content.ReadAsStringAsync());
        var errori = (await Leggi<JsonElement>(r)).GetProperty("errors");
        Assert.True(errori.TryGetProperty(campo, out _), errori.ToString());
    }

    public static async Task<ScenarioListaLavori> PreparaAsync(AppFactory f)
    {
        var d = await f.CreaDueAziendeAsync();
        var s = Guid.NewGuid().ToString("N")[..8];
        await f.SeedAsync(async db =>
        {
            Dipendente Nuovo(int azienda, string email, string nome, bool registraOre = true, bool attivo = true)
            {
                var x = AppFactory.NuovoDipendente(azienda, email, attivo: attivo);
                x.Nome = nome; x.RegistraOre = registraOre;
                return x;
            }
            db.Dipendenti.AddRange(Nuovo(d.AziendaA, $"marco-{s}@test.it", "Marco"),
                Nuovo(d.AziendaA, $"ufficio-{s}@test.it", "Paola", registraOre: false),
                Nuovo(d.AziendaA, $"ex-{s}@test.it", "Ex", attivo: false),
                Nuovo(d.AziendaB, $"collega-b-{s}@test.it", "Bruno"));
            await db.SaveChangesAsync();
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CostoOrario, 32.00m));
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == d.EmailOperatoreA)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Nome, "Luca"));
            // Gli amministratori non registrano ore: così le simulazioni riguardano solo Luca e Marco.
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == d.EmailAdminA || x.Email == d.EmailAdminB)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.RegistraOre, false));
        });
        var ids = await f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB).ToDictionaryAsync(x => x.Email, x => x.Id));

        var admin = d.AdminA();
        var adminB = d.AdminB();
        static object NuovoCliente(string nome, string via) => new
        {
            tipo = "Privato", nome,
            indirizzi = new object[] { new { etichetta = "Villa", via, cap = "20900", comune = "Monza", provincia = "MB" } },
        };
        static int Id(JsonElement e) => e.GetProperty("id").GetInt32();
        static int Indirizzo(JsonElement e) => e.GetProperty("indirizzi")[0].GetProperty("id").GetInt32();
        Task<JsonElement> Crea(HttpClient c, int azienda, string percorso, object corpo)
            => Creato<JsonElement>(c, Url(azienda, percorso), corpo);

        var potatura = Id(await Crea(admin, d.AziendaA, "tipi-attivita", new { nome = "Potatura siepi" }));
        var cliente = await Crea(admin, d.AziendaA, "clienti", NuovoCliente("Giulia Verdi", "Via Roma 12"));
        var condominio = await Crea(admin, d.AziendaA, "clienti", NuovoCliente("Condominio Le Rose", "Via Milano 2"));
        var clienteB = await Crea(adminB, d.AziendaB, "clienti", NuovoCliente("Cliente di B", "Via Torino 3"));
        var attivitaB = Id(await Crea(adminB, d.AziendaB, "tipi-attivita", new { nome = "Attività di B" }));

        return new ScenarioListaLavori(f, d, d.AziendaA, d.AziendaB, admin, adminB, d.OperatoreA(), ids[d.EmailOperatoreA],
            ids[$"marco-{s}@test.it"], ids[$"ufficio-{s}@test.it"], ids[$"ex-{s}@test.it"], ids[$"collega-b-{s}@test.it"],
            potatura, Id(cliente), Indirizzo(cliente), Id(condominio), Indirizzo(condominio), Id(clienteB), Indirizzo(clienteB),
            attivitaB);
    }

    public LavoroDaFareRequest Voce(int ore = 20, string descrizione = "Rifacimento prato", int? preferito = null,
        DateOnly? nonPrimaDel = null, DateOnly? entroIl = null, string? note = null)
        => new(Potatura, descrizione, Cliente, Villa, preferito, ore * 60, nonPrimaDel, entroIl, note);

    public Task<LavoroDaFareDto> CreaVoce(LavoroDaFareRequest req) => Creato<LavoroDaFareDto>(Admin, A("lista-lavori"), req);

    public async Task<LavoroDaFareDto> LeggiVoce(int id)
        => (await Admin.GetFromJsonAsync<LavoroDaFareDto>(A($"lista-lavori/{id}"), Json))!;

    /// <summary>Lavoro pianificato a mano, di norma da Giulia Verdi e per Luca; <c>minuti</c> null = senza durate.</summary>
    public LavoroPianificatoRequest Lavoro(DateOnly data, int? voceId, int? minuti = 240, TimeOnly? ora = null,
        params int[] dipendenti)
        => new(data, ora, Cliente, Villa, [.. dipendenti.Length > 0 ? dipendenti : [LucaId]],
            [new AttivitaPrevistaRequest(Potatura, minuti, null)], null, voceId);

    public Task<LavoroPianificatoDto> Pianifica(LavoroPianificatoRequest req)
        => Creato<LavoroPianificatoDto>(Admin, A("lavori-pianificati"), req);
}
