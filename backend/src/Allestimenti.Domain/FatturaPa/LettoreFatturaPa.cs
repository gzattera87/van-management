using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Allestimenti.Domain.FatturaPa;

public record FornitoreLetto(string IdPaese, string? PartitaIva, string? CodiceFiscale, string? Denominazione, string? Nome,
    string? Cognome, string? Via, string? Cap, string? Comune, string? Provincia, string? Email, string? Telefono);

public record ScadenzaLetta(DateOnly Data, decimal Importo);

/// <summary>Importi e scadenze come nel file, sempre positivi per una nota di credito (TD04).</summary>
public record FatturaLetta(FornitoreLetto Fornitore, string? DestinatarioPartitaIva, string TipoDocumento, string Numero,
    DateOnly Data, decimal Imponibile, decimal Iva, decimal Totale, IReadOnlyList<ScadenzaLetta> Scadenze,
    bool ScadenzeDalFile);

/// <summary>Un file da leggere: quello caricato o una voce dello zip. Con un errore non ha contenuto.</summary>
public record FileRicevuto(string Nome, byte[] Contenuto, string? Errore = null);

public sealed class FatturaNonValidaException(string messaggio) : Exception(messaggio);

/// <summary>Legge le fatture ricevute. I file vengono da terzi: niente DTD, niente entità esterne, dimensioni limitate.</summary>
public static class LettoreFatturaPa
{
    public const int DimensioneMassima = 5 * 1024 * 1024;
    public const int MassimoFile = 50;
    private const decimal ImportoMassimo = 9_999_999_999.99m;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static LettoreFatturaPa() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>Il file stesso, o le voci di uno zip; chi supera i limiti torna con l'errore, senza fermare gli altri.</summary>
    public static IReadOnlyList<FileRicevuto> Apri(string nome, byte[] contenuto)
    {
        if (!nome.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return [contenuto.Length > DimensioneMassima ? new FileRicevuto(nome, [], "Il file supera 5 MB") : new FileRicevuto(nome, contenuto)];
        try
        {
            using var zip = new ZipArchive(new MemoryStream(contenuto), ZipArchiveMode.Read);
            var file = new List<FileRicevuto>();
            foreach (var voce in zip.Entries.Where(e => e.Name.Length > 0))
            {
                // Un in più per accorgersi dell'eccesso senza estrarre il resto.
                if (file.Count > MassimoFile) break;
                var dentro = $"{nome}/{voce.FullName}";
                using var origine = voce.Open();
                // La dimensione dichiarata dallo zip non è affidabile: si conta leggendo.
                var buffer = new byte[DimensioneMassima + 1];
                var letti = origine.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                file.Add(letti > DimensioneMassima ? new FileRicevuto(dentro, [], "Il file supera 5 MB")
                    : new FileRicevuto(dentro, buffer[..letti]));
            }
            return file.Count > 0 ? file : [new FileRicevuto(nome, [], "Lo zip è vuoto")];
        }
        catch (InvalidDataException)
        {
            return [new FileRicevuto(nome, [], "Lo zip non è leggibile")];
        }
    }

    /// <summary>Le fatture di un file (più di una se è un lotto).</summary>
    public static IReadOnlyList<FatturaLetta> Leggi(string nome, byte[] contenuto)
    {
        if (contenuto.Length > DimensioneMassima) throw new FatturaNonValidaException("Il file supera 5 MB");
        if (nome.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase)) contenuto = ContenutoFirmato(contenuto);
        else if (!nome.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            throw new FatturaNonValidaException("Si leggono solo file .xml, .p7m o .zip");

        XDocument documento;
        try
        {
            var impostazioni = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var lettore = XmlReader.Create(new MemoryStream(contenuto), impostazioni);
            documento = XDocument.Load(lettore);
        }
        catch (Exception e) when (e is XmlException or ArgumentException or DecoderFallbackException)
        {
            throw new FatturaNonValidaException("Il file non è un XML valido (le definizioni DTD non sono ammesse)");
        }
        var radice = documento.Root!;
        if (radice.Name.LocalName != "FatturaElettronica") throw new FatturaNonValidaException("Il file non è una fattura elettronica");

        var testata = Obbligatorio(radice, "FatturaElettronicaHeader");
        var cedente = Obbligatorio(testata, "CedentePrestatore");
        var anagrafici = Obbligatorio(cedente, "DatiAnagrafici");
        var sede = cedente.Element("Sede");
        var idPaese = Testo(anagrafici, "IdFiscaleIVA", "IdPaese")?.ToUpperInvariant() ?? "IT";
        var fornitore = new FornitoreLetto(idPaese, Testo(anagrafici, "IdFiscaleIVA", "IdCodice"),
            Testo(anagrafici, "CodiceFiscale")?.ToUpperInvariant(), Testo(anagrafici, "Anagrafica", "Denominazione"),
            Testo(anagrafici, "Anagrafica", "Nome"), Testo(anagrafici, "Anagrafica", "Cognome"), Testo(sede, "Indirizzo"),
            Testo(sede, "CAP"), Testo(sede, "Comune"), Testo(sede, "Provincia")?.ToUpperInvariant(),
            Testo(cedente, "Contatti", "Email"), Testo(cedente, "Contatti", "Telefono"));
        if (fornitore.PartitaIva is null && fornitore.CodiceFiscale is null)
            throw new FatturaNonValidaException("Manca la partita IVA o il codice fiscale del fornitore");
        if (fornitore.Denominazione is null && fornitore.Cognome is null)
            throw new FatturaNonValidaException("Manca il nome del fornitore");
        var destinatario = Testo(testata, "CessionarioCommittente", "DatiAnagrafici", "IdFiscaleIVA", "IdCodice");

        var corpi = radice.Elements("FatturaElettronicaBody").ToList();
        if (corpi.Count == 0) throw new FatturaNonValidaException("Il file non contiene fatture");
        return [.. corpi.Select(c => Corpo(c, fornitore, destinatario))];
    }

    private static FatturaLetta Corpo(XElement corpo, FornitoreLetto fornitore, string? destinatario)
    {
        var generali = Obbligatorio(Obbligatorio(corpo, "DatiGenerali"), "DatiGeneraliDocumento");
        var tipo = Testo(generali, "TipoDocumento") is { Length: 4 } t ? t : throw new FatturaNonValidaException("Tipo di documento mancante");
        var numero = Testo(generali, "Numero") is { Length: <= 20 } n ? n : throw new FatturaNonValidaException("Numero del documento mancante o troppo lungo");
        var data = Data(Testo(generali, "Data")) ?? throw new FatturaNonValidaException("Data del documento mancante");
        var nota = tipo == "TD04";
        decimal Segno(decimal v) => nota ? Math.Abs(v) : v;

        var riepiloghi = corpo.Element("DatiBeniServizi")?.Elements("DatiRiepilogo").ToList() ?? [];
        if (riepiloghi.Count == 0) throw new FatturaNonValidaException("Manca il riepilogo IVA");
        var imponibile = Segno(Limitato(riepiloghi.Sum(r => Importo(r, "ImponibileImporto"))));
        var iva = Segno(Limitato(riepiloghi.Sum(r => Importo(r, "Imposta"))));
        var totale = generali.Element("ImportoTotaleDocumento") is null
            ? imponibile + iva
            : Segno(Limitato(Importo(generali, "ImportoTotaleDocumento")));

        var scadenze = new List<ScadenzaLetta>();
        // Vero se il file indica almeno una data: altrimenti le scadenze sono inventate alla data del documento.
        var dalFile = false;
        foreach (var d in corpo.Elements("DatiPagamento").Elements("DettaglioPagamento"))
        {
            var importo = Segno(Limitato(Importo(d, "ImportoPagamento")));
            if (importo == 0) continue;
            var scade = Data(Testo(d, "DataScadenzaPagamento"));
            if (scade is null && Data(Testo(d, "DataRiferimentoTerminiPagamento")) is { } riferimento
                && int.TryParse(Testo(d, "GiorniTerminiPagamento"), NumberStyles.None, Inv, out var giorni) && giorni <= 999)
                scade = riferimento.AddDays(giorni);
            dalFile |= scade is not null;
            scadenze.Add(new ScadenzaLetta(scade ?? data, importo));
        }
        if (scadenze.Count == 0 && totale != 0) scadenze.Add(new ScadenzaLetta(data, totale));
        return new FatturaLetta(fornitore, destinatario, tipo, numero, data, imponibile, iva, totale,
            [.. scadenze.OrderBy(s => s.Data)], dalFile);
    }

    /// <summary>Il contenuto di un p7m, senza verificare la firma: l'ha già fatto lo SdI.</summary>
    private static byte[] ContenutoFirmato(byte[] p7m)
    {
        try
        {
            // Alcuni programmi consegnano il p7m in Base64 invece che binario (che comincia con 0x30).
            if (p7m.Length > 0 && p7m[0] != 0x30)
                p7m = Convert.FromBase64String(string.Concat(Encoding.ASCII.GetString(p7m).Split('\n')
                    .Where(r => !r.StartsWith("-----", StringComparison.Ordinal)).Select(r => r.Trim())));
            var cms = new SignedCms();
            cms.Decode(p7m);
            return cms.ContentInfo.Content;
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            throw new FatturaNonValidaException("La busta firmata (p7m) non è leggibile");
        }
    }

    private static XElement Obbligatorio(XElement padre, string nome)
        => padre.Element(nome) ?? throw new FatturaNonValidaException($"Il file non è una fattura elettronica: manca {nome}");

    private static string? Testo(XElement? da, params string[] percorso)
    {
        foreach (var nome in percorso) da = da?.Element(nome);
        return string.IsNullOrWhiteSpace(da?.Value) ? null : da.Value.Trim();
    }

    private static DateOnly? Data(string? testo)
        => testo is { Length: >= 10 } && DateOnly.TryParseExact(testo[..10], "yyyy-MM-dd", Inv, DateTimeStyles.None, out var d) ? d : null;

    private static decimal Importo(XElement da, string nome)
        => decimal.TryParse(Testo(da, nome), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Inv, out var v)
            ? Limitato(Math.Round(v, 2, MidpointRounding.AwayFromZero))
            : throw new FatturaNonValidaException($"Importo mancante o non valido: {nome}");

    private static decimal Limitato(decimal v)
        => Math.Abs(v) <= ImportoMassimo ? v : throw new FatturaNonValidaException("Importo fuori misura");
}
