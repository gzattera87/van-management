using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;

namespace Allestimenti.Tests;

/// <summary>Calcolatore e generatore XML: funzioni pure, senza database.</summary>
public class FatturaElettronicaTests
{
    private static readonly DateOnly Oggi = new(2027, 3, 10);

    private static readonly CedenteFatturaPa Cedente = new("Allestimenti Rossi Srl", "01234567890", "01234567890", "RF01",
        "Via Roma 1", "20100", "Milano", "MI", "MI", "123456", 10000m, true, false, "0212345678", "info@rossi.it");

    private static readonly CessionarioFatturaPa Privato = new(FormaSoggetto.Privato, null, "Marco", "Riva", "IT", null,
        "RVIMRC80A01F205X", null, null, "Via Verdi 2", "20121", "Milano", "MI");

    private static readonly CessionarioFatturaPa Ditta = new(FormaSoggetto.Azienda, "Bianchi & Figli Spa", null, null, "IT",
        "09876543210", null, "ABCDEFG", null, "Via Po 3", "10100", "Torino", "TO");

    private static readonly CessionarioFatturaPa Estero = new(FormaSoggetto.Azienda, "Müller GmbH", null, null, "DE",
        "DE123456789", null, null, null, "Hauptstrasse 5", "10115", "Berlin", null);

    private static RigaFatturaPa Riga(string desc, decimal q, decimal prezzo, decimal sconto = 0, decimal iva = 22, string? natura = null, string? rif = null)
        => new(TipoRigaFattura.Normale, desc, "pz", q, prezzo, sconto, iva, natura, rif, CalcolatorePreventivo.ImportoRiga(q, prezzo, sconto));

    private static DocumentoFatturaPa Documento(CessionarioFatturaPa cliente, IReadOnlyList<RigaFatturaPa> righe,
        TipoFattura tipo = TipoFattura.Fattura, IReadOnlyList<DocumentoCollegato>? collegati = null, bool bollo = false)
    {
        var totale = GeneratoreFatturaPa.Riepilogo(righe).Totale;
        return new(tipo, new DateOnly(2027, 3, 8), "FT 15/2027", "Allestimento camper", Cedente, cliente, righe,
            collegati ?? [], "MP05", [new ScadenzaFatturaPa(new DateOnly(2027, 4, 7), totale)], "IT60X0542811101000000123456",
            bollo, GeneratoreFatturaPa.Progressivo(0));

    }

    [Fact]
    public void Acconto_con_due_aliquote_come_nel_design()
    {
        var commessa = new[] { new QuotaIva(22, null, 950m), new QuotaIva(10, null, 190m) };
        var acconto = CalcolatoreFattura.RipartisciAcconto(commessa, 342m);
        Assert.Equal([285m, 57m], acconto.Select(q => q.Imponibile));
        var t = CalcolatoreFattura.Totali(acconto.Select(q => new RigaDaTotalizzare(q.Percentuale, q.Natura, q.Imponibile)));
        Assert.Equal([62.70m, 5.70m], t.PerAliquota.Select(r => r.Iva));
        Assert.Equal(410.40m, t.Totale);
    }

    [Fact]
    public void Saldo_dopo_l_acconto_somma_al_totale_della_commessa()
    {
        var commessa = new[] { new QuotaIva(22, null, 950m), new QuotaIva(10, null, 190m) };
        var residuo = CalcolatoreFattura.Residuo(commessa, CalcolatoreFattura.RipartisciAcconto(commessa, 342m));
        Assert.Equal([665m, 133m], residuo.Select(q => q.Imponibile));
        var t = CalcolatoreFattura.Totali(residuo.Select(q => new RigaDaTotalizzare(q.Percentuale, q.Natura, q.Imponibile)));
        Assert.Equal([146.30m, 13.30m], t.PerAliquota.Select(r => r.Iva));
        Assert.Equal(957.60m, t.Totale);
        Assert.Equal(1368m, 410.40m + t.Totale);
    }

    [Fact]
    public void Ripartizione_a_tre_aliquote_somma_esattamente_l_acconto()
    {
        var commessa = new[] { new QuotaIva(22, null, 333.33m), new QuotaIva(10, null, 333.33m), new QuotaIva(0, "N2.2", 333.34m) };
        var acconto = CalcolatoreFattura.RipartisciAcconto(commessa, 100m);
        Assert.Equal(100m, acconto.Sum(q => q.Imponibile));
        Assert.Equal(3, acconto.Count);
    }

    [Fact]
    public void Sconto_per_aliquota_e_la_differenza_tra_imponibile_e_lordo()
    {
        var sconto = CalcolatoreFattura.Sconto([new QuotaIva(22, null, 1000m), new QuotaIva(10, null, 200m)],
            [new QuotaIva(22, null, 950m), new QuotaIva(10, null, 200m)]);
        var s = Assert.Single(sconto);
        Assert.Equal(-50m, s.Imponibile);
    }

    [Theory]
    [InlineData(0, "A0000")]
    [InlineData(1, "A0001")]
    [InlineData(36, "A0010")]
    public void Progressivo_del_file_parte_da_A0000(int contatore, string atteso)
        => Assert.Equal(atteso, GeneratoreFatturaPa.Progressivo(contatore));

    [Fact]
    public void Pulisci_toglie_emoji_e_caratteri_di_controllo()
        => Assert.Equal("Divano letto caffè", GeneratoreFatturaPa.Pulisci("Divano\u0001 letto \U0001F690 caffè"));

    [Fact]
    public void Xml_del_privato_e_valido_con_codice_destinatario_zero()
    {
        var xml = GeneratoreFatturaPa.Genera(Documento(Privato, [Riga("Divano letto", 1, 800m), Riga("Cavi 🚐", 2.5m, 12.40m, 10)]));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<CodiceDestinatario>0000000</CodiceDestinatario>", xml);
        Assert.Contains("<Nome>Marco</Nome>", xml);
        Assert.Contains("<Cognome>Riva</Cognome>", xml);
        Assert.DoesNotContain("🚐", xml);
        Assert.Contains("<TipoDocumento>TD01</TipoDocumento>", xml);
    }

    [Fact]
    public void Xml_dell_azienda_usa_il_codice_sdi_ed_e_valido()
    {
        var xml = GeneratoreFatturaPa.Genera(Documento(Ditta, [Riga("Impianto elettrico", 1, 1500m)]));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<CodiceDestinatario>ABCDEFG</CodiceDestinatario>", xml);
        Assert.Contains("<Denominazione>Bianchi &amp; Figli Spa</Denominazione>", xml);
    }

    [Fact]
    public void Xml_del_cliente_estero_usa_xxxxxxx_ed_e_valido()
    {
        var xml = GeneratoreFatturaPa.Genera(Documento(Estero, [Riga("Cuscini", 4, 50m)]));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<CodiceDestinatario>XXXXXXX</CodiceDestinatario>", xml);
    }

    [Fact]
    public void Xml_con_natura_riferimento_e_bollo_e_valido()
    {
        var xml = GeneratoreFatturaPa.Genera(Documento(Ditta, [Riga("Esportazione", 1, 120m, iva: 0, natura: "N4", rif: "Esente art. 10")], bollo: true));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<Natura>N4</Natura>", xml);
        Assert.Contains("<BolloVirtuale>SI</BolloVirtuale>", xml);
    }

    [Fact]
    public void Xml_con_sconto_finale_e_storno_acconto_e_valido()
    {
        var righe = new List<RigaFatturaPa>
        {
            Riga("Allestimento", 1, 1000m),
            new(TipoRigaFattura.Sconto, "Sconto", null, 1, -50m, 0, 22, null, null, -50m),
            new(TipoRigaFattura.StornoAcconto, "Acconto fattura FT 14/2027 del 01/03/2027", null, 1, -300m, 0, 22, null, null, -300m),
            new(TipoRigaFattura.Descrittiva, "Consegna entro aprile", null, 0, 0, 0, 22, null, null, 0m),
        };
        var xml = GeneratoreFatturaPa.Genera(Documento(Privato, righe, collegati: [new DocumentoCollegato("FT 14/2027", new DateOnly(2027, 3, 1))]));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<ImponibileImporto>650.00</ImponibileImporto>", xml);
        Assert.Contains("<IdDocumento>FT 14/2027</IdDocumento>", xml);
    }

    [Fact]
    public void Xml_della_nota_di_credito_e_td04_senza_pagamento()
    {
        var xml = GeneratoreFatturaPa.Genera(Documento(Privato, [Riga("Storno", 1, 100m)], TipoFattura.NotaCredito,
            [new DocumentoCollegato("FT 15/2027", new DateOnly(2027, 3, 8))]));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<TipoDocumento>TD04</TipoDocumento>", xml);
        Assert.DoesNotContain("DatiPagamento", xml);
    }

    [Fact]
    public void Xml_dell_acconto_e_td02()
    {
        var xml = GeneratoreFatturaPa.Genera(Documento(Privato, [Riga("Acconto", 1, 285m)], TipoFattura.Acconto));
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<TipoDocumento>TD02</TipoDocumento>", xml);
    }

    [Fact]
    public void Xml_non_valido_e_rifiutato_dallo_schema()
        => Assert.NotEmpty(ValidatoreSchemaFatturaPa.Valida(GeneratoreFatturaPa.Genera(Documento(Privato, [Riga("x", 1, 10m)]))
            .Replace("<Divisa>EUR</Divisa>", "<Divisa>EURO</Divisa>")));

    [Fact]
    public void Controlli_dello_sdi()
    {
        var senzaNatura = Documento(Privato, [Riga("x", 1, 10m, iva: 0)]);
        Assert.Contains(GeneratoreFatturaPa.Controlla(senzaNatura, Oggi), e => e.Contains("00400"));
        var generica = Documento(Privato, [Riga("x", 1, 10m, iva: 0, natura: "N2")]);
        Assert.Contains(GeneratoreFatturaPa.Controlla(generica, Oggi), e => e.Contains("00445"));
        var conNaturaSuAliquota = Documento(Privato, [Riga("x", 1, 10m, natura: "N4")]);
        Assert.Contains(GeneratoreFatturaPa.Controlla(conNaturaSuAliquota, Oggi), e => e.Contains("00401"));
        var futura = Documento(Privato, [Riga("x", 1, 10m)]) with { Data = Oggi.AddDays(1) };
        Assert.Contains(GeneratoreFatturaPa.Controlla(futura, Oggi), e => e.Contains("00403"));
        var vecchia = Documento(Privato, [Riga("x", 1, 10m)], collegati: [new DocumentoCollegato("FT 1/2027", new DateOnly(2027, 3, 9))]);
        Assert.Contains(GeneratoreFatturaPa.Controlla(vecchia, Oggi), e => e.Contains("00418"));
        Assert.Empty(GeneratoreFatturaPa.Controlla(Documento(Privato, [Riga("x", 1, 10m)]), Oggi));
    }

    [Fact]
    public void Dati_mancanti_e_pubblica_amministrazione()
    {
        var senzaCapEcf = Privato with { Cap = null, CodiceFiscale = null };
        Assert.Equal(["partita IVA o codice fiscale", "CAP"], GeneratoreFatturaPa.DatiClienteMancanti(senzaCapEcf));
        Assert.True(GeneratoreFatturaPa.EPubblicaAmministrazione(Ditta with { CodiceSdi = "UFABCD" }));
        Assert.False(GeneratoreFatturaPa.EPubblicaAmministrazione(Ditta));
        Assert.Contains("partita IVA", GeneratoreFatturaPa.DatiCedenteMancanti(Cedente with { PartitaIva = null }));
    }
}
