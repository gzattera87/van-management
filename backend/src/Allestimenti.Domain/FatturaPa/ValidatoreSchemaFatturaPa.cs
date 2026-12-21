using System.Reflection;
using System.Xml;
using System.Xml.Schema;

namespace Allestimenti.Domain.FatturaPa;

/// <summary>Validazione sullo schema ufficiale FatturaPA 1.2.2 (incorporato, senza accesso alla rete).</summary>
public static class ValidatoreSchemaFatturaPa
{
    public const string VersioneSchema = "1.2.2";
    private static readonly Lazy<XmlSchemaSet> Schemi = new(Carica);

    private static Stream Risorsa(string nome)
    {
        var asm = typeof(ValidatoreSchemaFatturaPa).Assembly;
        var chiave = asm.GetManifestResourceNames().Single(n => n.EndsWith(nome, StringComparison.Ordinal));
        return asm.GetManifestResourceStream(chiave)!;
    }

    private static XmlSchemaSet Carica()
    {
        var set = new XmlSchemaSet { XmlResolver = null };
        // Lo schema delle firme ha un DOCTYPE: si legge a parte, così l'import dello schema principale non va in rete.
        var impostazioni = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse, XmlResolver = null };
        using (var dsig = XmlReader.Create(Risorsa("xmldsig-core-schema.xsd"), impostazioni))
            set.Add("http://www.w3.org/2000/09/xmldsig#", dsig);
        using (var main = XmlReader.Create(Risorsa("Schema_del_file_xml_FatturaPA_v1.2.2.xsd"), impostazioni))
            set.Add(Generatore.Namespace, main);
        set.Compile();
        return set;
    }

    private static class Generatore { public const string Namespace = GeneratoreFatturaPa.Namespace; }

    /// <summary>Gli errori di schema; vuoto se l'XML è valido.</summary>
    public static IReadOnlyList<string> Valida(string xml)
    {
        var errori = new List<string>();
        var impostazioni = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = Schemi.Value, XmlResolver = null };
        impostazioni.ValidationEventHandler += (_, e) => errori.Add(e.Message);
        try
        {
            using var lettore = XmlReader.Create(new StringReader(xml), impostazioni);
            while (lettore.Read()) { }
        }
        catch (XmlException e) { errori.Add(e.Message); }
        return errori;
    }
}
