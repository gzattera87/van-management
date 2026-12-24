using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

public class CalcolatorePesoTests
{
    private static readonly MasseVeicolo Furgone = new(3500, 2100, 4, 6000);

    [Fact]
    public void Esempio_del_design()
    {
        var r = CalcolatorePeso.Calcola([new("Allestimento", 620, 0, false, 1)], false, Furgone);

        Assert.Equal(325, r.RiservaPropostaKg);
        Assert.Equal(455m, r.PortataResiduaKg);
        Assert.Empty(r.SenzaPeso);
        Assert.Empty(r.DatiMancanti);
    }

    [Theory]
    // Non completata: conta il maggiore tra previsto e prelevato; completata: il prelevato.
    [InlineData(false, 10, 4, 10)]
    [InlineData(false, 10, 12, 12)]
    [InlineData(true, 10, 4, 4)]
    public void Previsto_e_prelevato(bool completata, decimal previsto, decimal prelevato, decimal atteso)
        => Assert.Equal(atteso, CalcolatorePeso.Calcola([new("A", previsto, prelevato, true, 1)], completata, Furgone).PesoKg);

    [Fact]
    public void Componenti_senza_peso_masse_mancanti_e_riserva_corretta()
    {
        var parziale = CalcolatorePeso.Calcola(
            [new("Frigo", 1, 0, false, 30), new("Telo", 2, 0, false, null), new("Reso tutto", 0, 0, false, null)],
            false, new MasseVeicolo(null, null, null, null));

        Assert.Equal(30m, parziale.PesoKg);
        Assert.Equal(["Telo"], parziale.SenzaPeso);
        Assert.Null(parziale.PortataResiduaKg);
        Assert.Equal(["massa massima", "massa in ordine di marcia", "posti omologati", "lunghezza"], parziale.DatiMancanti);

        // Con la riserva corretta a mano posti e lunghezza non servono; il risultato può essere negativo.
        var corretta = CalcolatorePeso.Calcola([new("A", 1500, 0, false, 1)], false, new(3500, 2100, null, null), 100);
        Assert.Equal(-200m, corretta.PortataResiduaKg);
        Assert.Empty(corretta.DatiMancanti);
    }
}

[Collection("pg")]
public class FascicoliTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly byte[] Pdf = "%PDF-1.7\ncontenuto di prova"u8.ToArray();
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private HttpClient _admin = null!;
    private int _cliente;
    private int _veicolo;
    private int _modello;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _admin = _d.AdminA();
        var s = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Rossi", StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db =>
        {
            db.Soggetti.Add(s);
            await db.SaveChangesAsync();
        });
        _cliente = s.Id;
        _veicolo = (await Leggi<VeicoloDto>(await _u.PostAsJsonAsync($"{G}/veicoli", new VeicoloRequest("Fiat", "Ducato", "AB123CD",
            MassaMassimaKg: 3500, MassaInOrdineDiMarciaKg: 2100, PostiOmologati: 4, ProprietarioId: _cliente,
            LunghezzaMm: 6000, PrimaImmatricolazione: new DateOnly(2024, 3, 1)), Json))).Id;
        _modello = await _f.LeggiAsync(db => db.ModelliFascicolo.IgnoreQueryFilters()
            .Where(m => m.AziendaId == _d.AziendaA && m.Nome == "Autocaravan (M1)").Select(m => m.Id).SingleAsync());
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private string A => $"/api/v1/aziende/{_d.AziendaA}";
    private string G => $"{A}/gestione";
    private string F(int commessa, string cosa = "") => $"{G}/commesse/{commessa}/fascicolo{cosa}";

    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task Stato(HttpStatusCode atteso, Task<HttpResponseMessage> richiesta)
    {
        var r = await richiesta;
        Assert.True(r.StatusCode == atteso, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
    }

    private async Task<CommessaDto> CommessaAsync()
        => await Leggi<CommessaDto>(await _u.PostAsJsonAsync($"{G}/commesse", new ApriCommessaRequest(
            TipoCommessa.Intervento, SoggettoId: _cliente, VeicoloId: _veicolo, Titolo: "Collaudo"), Json));

    private async Task<FascicoloDto> FascicoloAsync(int commessa)
        => await Leggi<FascicoloDto>(await _u.PostAsJsonAsync(F(commessa), new NuovoFascicoloRequest(_modello), Json));

    private async Task<FascicoloDto> VoceAsync(int commessa, int voce, StatoVoce stato)
        => await Leggi<FascicoloDto>(await _u.PutAsJsonAsync(F(commessa, $"/voci/{voce}"), new VoceFascicoloRequest(stato), Json));

    private static MultipartFormDataContent File(byte[] dati, string nome)
    {
        var parte = new ByteArrayContent(dati);
        parte.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { parte, "file", nome } };
    }

    private Task<HttpResponseMessage> AllegaAsync(int commessa, int voce, byte[] dati, string nome = "relazione.pdf")
        => _u.PostAsync(F(commessa, $"/voci/{voce}/allegati"), File(dati, nome));

    [Fact]
    public async Task Creazione_avanzamento_e_secondo_fascicolo()
    {
        var c = await CommessaAsync();
        await Stato(HttpStatusCode.NoContent, _u.GetAsync(F(c.Id)));
        var f = await FascicoloAsync(c.Id);

        Assert.True(f.DaConfermare);
        Assert.Equal((10, 0), (f.Obbligatorie, f.Presenti));
        await Stato(HttpStatusCode.Conflict, _u.PostAsJsonAsync(F(c.Id), new NuovoFascicoloRequest(_modello), Json));

        // Il gas non c'è: non conta tra le obbligatorie né tra le mancanti.
        var gas = f.Voci.Single(v => v.Titolo.StartsWith("Impianto gas", StringComparison.Ordinal));
        await VoceAsync(c.Id, gas.Id, StatoVoce.NonApplicabile);
        foreach (var v in f.Voci.Where(v => v.Id != gas.Id).Take(6)) await VoceAsync(c.Id, v.Id, StatoVoce.Presente);
        f = await Leggi<FascicoloDto>(await _u.GetAsync(F(c.Id)));
        Assert.Equal((9, 6, 3), (f.Obbligatorie, f.Presenti, f.Mancanti.Count));
        Assert.DoesNotContain(gas.Titolo, f.Mancanti);

        f = await Leggi<FascicoloDto>(await _u.PostAsJsonAsync(F(c.Id, "/voci"), new NuovaVoceRequest("Libretto del frigo"), Json));
        Assert.Equal((10, "Libretto del frigo"), (f.Obbligatorie, f.Voci[^1].Titolo));
    }

    [Fact]
    public async Task Modello_modificato_e_confermato()
    {
        var c = await CommessaAsync();
        var prima = await FascicoloAsync(c.Id);
        var admin = $"{A}/admin/modelli-fascicolo";
        var m = await Leggi<ModelloDto>(await _u.GetAsync($"{G}/modelli-fascicolo/{_modello}"));
        var modifica = new ModelloRequest(m.Nome, [.. m.Voci, new("Voce in più", true)], Confermato: true);

        await Stato(HttpStatusCode.Forbidden, _u.PutAsJsonAsync($"{admin}/{_modello}", modifica, Json));
        var salvato = await Leggi<ModelloDto>(await _admin.PutAsJsonAsync($"{admin}/{_modello}", modifica, Json));
        Assert.Equal(11, salvato.Voci.Count);
        Assert.NotNull(salvato.ConfermatoIl);

        var dopo = await Leggi<FascicoloDto>(await _u.GetAsync(F(c.Id)));
        Assert.Equal(prima.Voci.Select(v => (v.Id, v.Titolo)), dopo.Voci.Select(v => (v.Id, v.Titolo)));
        Assert.False(dopo.DaConfermare);

        // Usato da un fascicolo: si disattiva e non si sceglie più.
        await Stato(HttpStatusCode.OK, _admin.DeleteAsync($"{admin}/{_modello}"));
        await Stato(HttpStatusCode.BadRequest,
            _u.PostAsJsonAsync(F((await CommessaAsync()).Id), new NuovoFascicoloRequest(_modello), Json));
    }

    [Fact]
    public async Task Allegati_foto_e_zip()
    {
        var c = await CommessaAsync();
        var f = await FascicoloAsync(c.Id);
        var (prima, seconda) = (f.Voci[0].Id, f.Voci[1].Id);

        await Stato(HttpStatusCode.BadRequest, AllegaAsync(c.Id, prima, [(byte)'M', (byte)'Z', 0x90, 0, 3, 0], "finta.pdf"));
        await Stato(HttpStatusCode.BadRequest, AllegaAsync(c.Id, prima, [.. Pdf, .. new byte[FileAllegati.DimensioneMassima]]));
        await Stato(HttpStatusCode.Created, AllegaAsync(c.Id, prima, Pdf, "../../relazione.exe"));
        await Stato(HttpStatusCode.Created, AllegaAsync(c.Id, seconda, Pdf));
        f = await Leggi<FascicoloDto>(await AllegaAsync(c.Id, seconda, Pdf));
        Assert.Equal("relazione.exe.pdf", f.Voci[0].Allegati.Single().NomeFile);

        // Una foto della commessa si collega senza copiarla.
        var foto = new MultipartFormDataContent
        {
            { new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0xFF, 0xD9]), "file", "telaio.jpg" },
            { new StringContent("Arrivo"), "momento" },
        };
        await Stato(HttpStatusCode.Created, _u.PostAsync($"{A}/commesse/{c.Id}/foto", foto));
        var fotoId = await _f.LeggiAsync(db => db.FotoCommesse.IgnoreQueryFilters().Select(x => x.Id).SingleAsync());
        var collegamento = new MultipartFormDataContent { { new StringContent(fotoId.ToString()), "fotoId" } };
        f = await Leggi<FascicoloDto>(await _u.PostAsync(F(c.Id, $"/voci/{seconda}/allegati"), collegamento));
        var collegata = f.Voci[1].Allegati.Single(a => a.FotoId == fotoId);
        Assert.Equal(3, f.Voci[1].Allegati.Count);
        Assert.Single(Directory.EnumerateFiles(_f.CartellaArchivio, "*.jpg", SearchOption.AllDirectories));

        var risposta = await _u.GetAsync(F(c.Id, "/zip"));
        Assert.Equal("application/zip", risposta.Content.Headers.ContentType!.MediaType);
        using (var zip = new ZipArchive(await risposta.Content.ReadAsStreamAsync()))
        {
            var nomi = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Equal(4, nomi.Count);
            Assert.StartsWith("01 - Relazione tecnica", nomi[0]);
            Assert.EndsWith("/relazione.exe.pdf", nomi[0]);
            Assert.EndsWith("/relazione.pdf", nomi[1]);
            Assert.EndsWith("/relazione (2).pdf", nomi[2]);
            using var contenuto = new MemoryStream();
            await using (var s = zip.Entries[0].Open()) await s.CopyToAsync(contenuto);
            Assert.Equal(Pdf, contenuto.ToArray());
        }

        // Eliminare il collegamento lascia la foto; eliminare un allegato toglie il file.
        await Stato(HttpStatusCode.OK, _u.DeleteAsync(F(c.Id, $"/voci/{seconda}/allegati/{collegata.Id}")));
        Assert.Single(Directory.EnumerateFiles(_f.CartellaArchivio, "*.jpg", SearchOption.AllDirectories));
        await Stato(HttpStatusCode.OK, _u.DeleteAsync(F(c.Id, $"/voci/{prima}/allegati/{f.Voci[0].Allegati[0].Id}")));
        Assert.Equal(2, Directory.EnumerateFiles(_f.CartellaArchivio, "*.pdf", SearchOption.AllDirectories).Count());
    }

    [Fact]
    public async Task Consegna_con_documenti_mancanti_ed_elenco_incompleti()
    {
        var c = await CommessaAsync();
        var f = await FascicoloAsync(c.Id);
        var stato = $"{G}/commesse/{c.Id}/stato";
        await Stato(HttpStatusCode.OK, _u.PostAsJsonAsync(stato, new StatoCommessaRequest(StatoCommessa.InLavorazione), Json));
        await Stato(HttpStatusCode.OK,
            _u.PostAsJsonAsync(stato, new StatoCommessaRequest(StatoCommessa.Completata, ConfermaFasi: true), Json));

        var rifiuto = await _u.PostAsJsonAsync(stato, new StatoCommessaRequest(StatoCommessa.Consegnata), Json);
        Assert.Equal(HttpStatusCode.Conflict, rifiuto.StatusCode);
        var corpo = await rifiuto.Content.ReadAsStringAsync();
        Assert.Contains("documenti-mancanti", corpo);
        Assert.Contains("Pesata del veicolo finito", corpo);
        await Stato(HttpStatusCode.OK,
            _u.PostAsJsonAsync(stato, new StatoCommessaRequest(StatoCommessa.Consegnata, ConfermaDocumenti: true), Json));

        async Task<List<FascicoloIncompletoDto>> Incompleti()
            => await Leggi<List<FascicoloIncompletoDto>>(await _u.GetAsync($"{G}/fascicoli/incompleti"));
        Assert.Equal(10, Assert.Single(await Incompleti()).Mancanti.Count);

        foreach (var v in f.Voci) f = await VoceAsync(c.Id, v.Id, StatoVoce.Presente);
        Assert.Empty(await Incompleti());

        await Stato(HttpStatusCode.BadRequest,
            _u.PutAsJsonAsync(F(c.Id), new FascicoloRequest(Esito: EsitoCollaudo.Superato, Xmin: f.Xmin), Json));
        var integrare = new FascicoloRequest(new DateOnly(2026, 12, 1), EsitoCollaudo.DaIntegrare, "PR-1",
            Note: "Manca un disegno", Xmin: f.Xmin);
        await Stato(HttpStatusCode.OK, _u.PutAsJsonAsync(F(c.Id), integrare, Json));
        Assert.Equal(EsitoCollaudo.DaIntegrare, Assert.Single(await Incompleti()).Esito);
        // La versione letta prima non vale più.
        await Stato(HttpStatusCode.Conflict, _u.PutAsJsonAsync(F(c.Id), integrare, Json));
    }

    [Fact]
    public async Task Peso_di_commessa_e_preventivo()
    {
        var unita = await _f.UnitaIdAsync(_d.AziendaA, "pz");
        var pesante = new Articolo { Codice = "MOB", Descrizione = "Mobile", PesoKg = 62m };
        var ignoto = new Articolo { Codice = "TEL", Descrizione = "Telo" };
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters()
                .FirstAsync(x => x.AziendaId == _d.AziendaA && x.Predefinita);
            foreach (var a in new[] { pesante, ignoto })
            {
                a.AziendaId = _d.AziendaA; a.UnitaMisuraId = unita; a.AliquotaIvaId = aliquota.Id;
                a.Tipo = TipoArticolo.Materiale; a.GestitoAMagazzino = true; a.Costo = 1; a.PrezzoListino = 2;
                db.Articoli.Add(a);
            }
            await db.SaveChangesAsync();
        });

        var preventivo = await Leggi<JsonElement>(await _u.PostAsJsonAsync($"{G}/preventivi", new PreventivoRequest(_cliente,
            "Allestimento", _veicolo, Rapido: true, Sezioni:
            [
                new([
                    new(TipoRiga.Articolo, ArticoloId: pesante.Id, Quantita: 10),
                    new(TipoRiga.Articolo, ArticoloId: ignoto.Id, Quantita: 1),
                ]),
            ]), Json));
        var url = $"{G}/preventivi/{preventivo.GetProperty("id").GetInt32()}/peso";
        var p = await Leggi<PesoDto>(await _u.GetAsync(url));
        Assert.Equal((620m, 325, 455m, true), (p.PesoKg, p.RiservaKg, p.PortataResiduaKg, p.Parziale));
        Assert.Equal(["Telo"], p.SenzaPeso);

        // In commessa conta il prelevato; la riserva si corregge nel fascicolo.
        var c = await CommessaAsync();
        await Stato(HttpStatusCode.OK, _u.PostAsJsonAsync($"{A}/commesse/{c.Id}/prelievi",
            new PrelievoRequest([new(pesante.Id, 25, Guid.NewGuid())]), Json));
        p = await Leggi<PesoDto>(await _u.GetAsync($"{G}/commesse/{c.Id}/peso"));
        Assert.Equal((1550m, -475m, false), (p.PesoKg, p.PortataResiduaKg, p.RiservaCorretta));
        var f = await FascicoloAsync(c.Id);
        await Stato(HttpStatusCode.OK, _u.PutAsJsonAsync(F(c.Id), new FascicoloRequest(RiservaKg: 100, Xmin: f.Xmin), Json));
        p = await Leggi<PesoDto>(await _u.GetAsync($"{G}/commesse/{c.Id}/peso"));
        Assert.Equal((100, -250m, true), (p.RiservaKg, p.PortataResiduaKg, p.RiservaCorretta));

        await Stato(HttpStatusCode.NotFound, _d.AdminB().GetAsync($"/api/v1/aziende/{_d.AziendaB}/gestione/commesse/{c.Id}/peso"));
        await Stato(HttpStatusCode.NotFound, _d.AdminB().GetAsync(url.Replace($"/aziende/{_d.AziendaA}/", $"/aziende/{_d.AziendaB}/")));
    }

    [Fact]
    public async Task Ruoli_altra_azienda_e_veicolo()
    {
        var c = await CommessaAsync();
        var f = await FascicoloAsync(c.Id);
        var voce = f.Voci[0].Id;
        f = await Leggi<FascicoloDto>(await AllegaAsync(c.Id, voce, Pdf));
        var allegato = f.Voci[0].Allegati.Single();
        // L'archivio locale non firma: il file passa dalla rotta, con gli stessi controlli.
        Assert.Equal($"commesse/{c.Id}/fascicolo/voci/{voce}/allegati/{allegato.Id}/file", allegato.Url);
        Assert.Equal(Pdf, await _u.GetByteArrayAsync($"{G}/{allegato.Url}"));

        var b = _d.AdminB();
        var diB = $"/api/v1/aziende/{_d.AziendaB}/gestione";
        foreach (var percorso in new[] { $"commesse/{c.Id}/fascicolo", $"commesse/{c.Id}/fascicolo/zip", allegato.Url })
        {
            await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().GetAsync($"{G}/{percorso}"));
            await Stato(HttpStatusCode.NotFound, b.GetAsync($"{diB}/{percorso}"));
            await Stato(HttpStatusCode.NotFound, b.GetAsync($"{G}/{percorso}"));
        }
        await Stato(HttpStatusCode.NotFound, b.PostAsync($"{diB}/commesse/{c.Id}/fascicolo/voci/{voce}/allegati", File(Pdf, "x.pdf")));
        await Stato(HttpStatusCode.NotFound, b.GetAsync($"{diB}/modelli-fascicolo/{_modello}"));
        Assert.Empty(await Leggi<List<FascicoloIncompletoDto>>(await b.GetAsync($"{diB}/fascicoli/incompleti")));

        foreach (var lunghezza in new[] { 600, 20_000 })
            await Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{G}/veicoli/{_veicolo}",
                new VeicoloRequest("Fiat", "Ducato", "AB123CD", LunghezzaMm: lunghezza), Json));
        await Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{G}/veicoli/{_veicolo}", new VeicoloRequest("Fiat", "Ducato",
            "AB123CD", PrimaImmatricolazione: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2)), Json));
    }
}
