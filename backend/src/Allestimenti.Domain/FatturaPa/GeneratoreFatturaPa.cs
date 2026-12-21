using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain.FatturaPa;

/// <summary>Genera l'XML FatturaPA (FPR12, schema 1.2.x) e applica i controlli dello SdI prima dello schema.</summary>
public static class GeneratoreFatturaPa
{
    public const string Formato = "FPR12";
    public const string Namespace = "http://ivaservizi.agenziaentrate.gov.it/docs/xsd/fatture/v1.2";
    public const decimal ImportoBollo = 2.00m;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // --- Nome del file ---

    /// <summary>Cinque caratteri in base 36 da A0000, per non ripetere i nomi già usati da Odoo.</summary>
    public static string Progressivo(int contatore)
    {
        const string cifre = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        var v = 10L * 36 * 36 * 36 * 36 + contatore;
        var s = new char[5];
        for (var i = 4; i >= 0; i--) { s[i] = cifre[(int)(v % 36)]; v /= 36; }
        if (v != 0) throw new InvalidOperationException("Progressivo del file esaurito");
        return new string(s);
    }

    public static string NomeFile(string codiceFiscaleAzienda, string progressivo) => $"IT{codiceFiscaleAzienda}_{progressivo}.xml";

    // --- Testi ---

    /// <summary>Toglie ciò che lo SdI non ammette: controlli, emoji e caratteri fuori da Latin-1 e dall'euro.</summary>
    public static string Pulisci(string? testo, int massimo = int.MaxValue)
    {
        if (string.IsNullOrEmpty(testo)) return "";
        var sb = new StringBuilder();
        foreach (var c in testo)
        {
            if (c is '\r' or '\n' or '\t') sb.Append(' ');
            else if (c is >= ' ' and <= '~' or >= '\u00A0' and <= '\u00FF' or '€') sb.Append(c);
        }
        var pulito = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return pulito.Length > massimo ? pulito[..massimo].TrimEnd() : pulito;
    }

    // --- Riepilogo ---

    public static RiepilogoFattura Riepilogo(IEnumerable<RigaFatturaPa> righe)
        => CalcolatoreFattura.Totali(righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva)
            .Select(r => new RigaDaTotalizzare(r.Percentuale, r.Natura, r.Importo)));

    // --- Controlli ---

    public static string CodiceDestinatario(CessionarioFatturaPa c)
        => c.IdPaese != Soggetto.Italia ? "XXXXXXX"
            : c.CodiceSdi is { Length: 7 } sdi ? sdi.ToUpperInvariant() : "0000000";

    /// <summary>Cliente di Forma Ente con codice ufficio di 6 caratteri: Pubblica Amministrazione.</summary>
    public static bool EPubblicaAmministrazione(CessionarioFatturaPa c) => c.CodiceSdi?.Trim().Length == 6;

    /// <summary>I dati che mancano al cedente; la fattura non si può emettere finché non si compilano le Impostazioni.</summary>
    public static IReadOnlyList<string> DatiCedenteMancanti(CedenteFatturaPa c)
    {
        var m = new List<string>();
        if (string.IsNullOrWhiteSpace(c.PartitaIva)) m.Add("partita IVA");
        if (string.IsNullOrWhiteSpace(c.CodiceFiscale)) m.Add("codice fiscale");
        if (string.IsNullOrWhiteSpace(c.Via)) m.Add("indirizzo della sede");
        if (c.Cap is not { Length: 5 }) m.Add("CAP della sede");
        if (string.IsNullOrWhiteSpace(c.Comune)) m.Add("comune della sede");
        if (string.IsNullOrWhiteSpace(c.Provincia)) m.Add("provincia della sede");
        return m;
    }

    public static IReadOnlyList<string> DatiClienteMancanti(CessionarioFatturaPa c)
    {
        var m = new List<string>();
        var privato = c.Forma == FormaSoggetto.Privato;
        if (privato ? string.IsNullOrWhiteSpace(c.Nome) || string.IsNullOrWhiteSpace(c.Cognome) : string.IsNullOrWhiteSpace(c.Denominazione))
            m.Add(privato ? "nome e cognome" : "denominazione");
        if (string.IsNullOrWhiteSpace(c.PartitaIva) && string.IsNullOrWhiteSpace(c.CodiceFiscale)) m.Add("partita IVA o codice fiscale");
        if (string.IsNullOrWhiteSpace(c.Via)) m.Add("indirizzo");
        if (c.IdPaese == Soggetto.Italia && c.Cap is not { Length: 5 }) m.Add("CAP");
        if (string.IsNullOrWhiteSpace(c.Comune)) m.Add("comune");
        if (c.IdPaese == Soggetto.Italia && string.IsNullOrWhiteSpace(c.Provincia)) m.Add("provincia");
        return m;
    }

    /// <summary>Controlli dello SdI applicati prima dello schema, con messaggi comprensibili. Vuoto se tutto va bene.</summary>
    public static IReadOnlyList<string> Controlla(DocumentoFatturaPa d, DateOnly oggi)
    {
        var errori = new List<string>();
        foreach (var (r, i) in d.Righe.Select((r, i) => (r, i + 1)))
        {
            if (r.Tipo == TipoRigaFattura.Descrittiva) continue;
            if ((r.Percentuale == 0) != (r.Natura is not null))
                errori.Add(r.Percentuale == 0
                    ? $"Riga {i}: l'aliquota allo 0% richiede la natura (SdI 00400)"
                    : $"Riga {i}: la natura vale solo con aliquota 0% (SdI 00401)");
            if (NatureIva.Errore(r.Natura) is { } n) errori.Add($"Riga {i}: {n} (SdI 00445)");
            if (r.Tipo == TipoRigaFattura.Normale
                && Math.Abs(r.Importo - CalcolatorePreventivo.ImportoRiga(r.Quantita, r.PrezzoUnitario, r.ScontoPercento)) > 0.01m)
                errori.Add($"Riga {i}: il totale non corrisponde a quantità × prezzo scontato (SdI 00423)");
        }
        if (d.Data > oggi) errori.Add("La data del documento è nel futuro (SdI 00403)");
        foreach (var c in d.Collegati.Where(c => d.Data < c.Data))
            errori.Add($"La data è precedente a quella del documento collegato {c.Numero} (SdI 00418)");

        var riepilogo = Riepilogo(d.Righe);
        foreach (var q in riepilogo.PerAliquota)
        {
            if (Math.Abs(q.Iva - q.Imponibile * q.Percentuale / 100) > 0.01m)
                errori.Add($"Aliquota {q.Percentuale}%: l'imposta non corrisponde all'imponibile (SdI 00421)");
        }
        var sommaRighe = d.Righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva).Sum(r => r.Importo);
        if (Math.Abs(riepilogo.Imponibile - sommaRighe) > 1m)
            errori.Add("L'imponibile non corrisponde alla somma delle righe (SdI 00422)");
        if (!d.Righe.Any(r => r.Tipo != TipoRigaFattura.Descrittiva)) errori.Add("La fattura non ha righe");
        return errori;
    }

    // --- XML ---

    private static string D(decimal v, int decimali = 2) => Math.Round(v, decimali, MidpointRounding.AwayFromZero).ToString("F" + decimali, Inv);

    public static string Genera(DocumentoFatturaPa d)
    {
        XNamespace p = Namespace;
        XNamespace ds = "http://www.w3.org/2000/09/xmldsig#";
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        var c = d.Cedente;
        var s = d.Cessionario;
        var codiceTrasmittente = Pulisci(c.CodiceFiscale ?? c.PartitaIva);

        var trasmissione = new XElement("DatiTrasmissione",
            new XElement("IdTrasmittente", new XElement("IdPaese", "IT"), new XElement("IdCodice", codiceTrasmittente)),
            new XElement("ProgressivoInvio", d.Progressivo),
            new XElement("FormatoTrasmissione", Formato),
            new XElement("CodiceDestinatario", CodiceDestinatario(s)));
        if (CodiceDestinatario(s) == "0000000" && !string.IsNullOrWhiteSpace(s.Pec))
            trasmissione.Add(new XElement("PECDestinatario", Pulisci(s.Pec, 256)));

        var cedente = new XElement("CedentePrestatore",
            new XElement("DatiAnagrafici",
                new XElement("IdFiscaleIVA", new XElement("IdPaese", "IT"), new XElement("IdCodice", Pulisci(c.PartitaIva))),
                Opz("CodiceFiscale", Pulisci(c.CodiceFiscale)),
                new XElement("Anagrafica", new XElement("Denominazione", Pulisci(c.RagioneSociale, 80))),
                new XElement("RegimeFiscale", c.RegimeFiscale)),
            Sede(c.Via, c.Cap, c.Comune, c.Provincia, "IT"));
        if (!string.IsNullOrWhiteSpace(c.ReaUfficio) && !string.IsNullOrWhiteSpace(c.ReaNumero))
        {
            var rea = new XElement("IscrizioneREA", new XElement("Ufficio", Pulisci(c.ReaUfficio).ToUpperInvariant()),
                new XElement("NumeroREA", Pulisci(c.ReaNumero, 20)));
            if (c.CapitaleSociale is { } cap) rea.Add(new XElement("CapitaleSociale", D(cap)));
            if (c.SocioUnico is { } su) rea.Add(new XElement("SocioUnico", su ? "SU" : "SM"));
            rea.Add(new XElement("StatoLiquidazione", c.InLiquidazione ? "LS" : "LN"));
            cedente.Add(rea);
        }
        if (!string.IsNullOrWhiteSpace(c.Telefono) || !string.IsNullOrWhiteSpace(c.Email))
            cedente.Add(new XElement("Contatti", Opz("Telefono", Pulisci(c.Telefono, 12)), Opz("Email", Pulisci(c.Email, 256))));

        var anagraficaCliente = s.Forma == FormaSoggetto.Privato
            ? new XElement("Anagrafica", new XElement("Nome", Pulisci(s.Nome, 60)), new XElement("Cognome", Pulisci(s.Cognome, 60)))
            : new XElement("Anagrafica", new XElement("Denominazione", Pulisci(s.Denominazione, 80)));
        var datiCliente = new XElement("DatiAnagrafici");
        if (!string.IsNullOrWhiteSpace(s.PartitaIva))
            datiCliente.Add(new XElement("IdFiscaleIVA", new XElement("IdPaese", s.IdPaese), new XElement("IdCodice", Pulisci(s.PartitaIva, 28))));
        datiCliente.Add(Opz("CodiceFiscale", Pulisci(s.CodiceFiscale?.ToUpperInvariant())), anagraficaCliente);
        var estero = s.IdPaese != Soggetto.Italia;
        var cessionario = new XElement("CessionarioCommittente", datiCliente,
            Sede(s.Via, estero && s.Cap is not { Length: 5 } ? "00000" : s.Cap, s.Comune, estero ? null : s.Provincia, s.IdPaese));

        var righeConImporto = d.Righe.ToList();
        var riepilogo = Riepilogo(righeConImporto);
        var generali = new XElement("DatiGeneraliDocumento",
            new XElement("TipoDocumento", CodiceTd(d.Tipo)),
            new XElement("Divisa", "EUR"),
            new XElement("Data", d.Data.ToString("yyyy-MM-dd", Inv)),
            new XElement("Numero", Pulisci(d.Numero, 20)));
        if (d.BolloVirtuale)
            generali.Add(new XElement("DatiBollo", new XElement("BolloVirtuale", "SI"), new XElement("ImportoBollo", D(ImportoBollo))));
        generali.Add(new XElement("ImportoTotaleDocumento", D(riepilogo.Totale)));
        foreach (var parte in Pezzi(Pulisci(d.Causale), 200)) generali.Add(new XElement("Causale", parte));

        var datiGenerali = new XElement("DatiGenerali", generali);
        foreach (var coll in d.Collegati)
            datiGenerali.Add(new XElement("DatiFattureCollegate",
                new XElement("IdDocumento", Pulisci(coll.Numero, 20)),
                new XElement("Data", coll.Data.ToString("yyyy-MM-dd", Inv))));

        var beni = new XElement("DatiBeniServizi");
        var n = 0;
        foreach (var r in righeConImporto)
        {
            n++;
            var linea = new XElement("DettaglioLinee", new XElement("NumeroLinea", n),
                new XElement("Descrizione", Pulisci(r.Descrizione, 1000)));
            if (r.Tipo == TipoRigaFattura.Descrittiva)
            {
                linea.Add(new XElement("PrezzoUnitario", D(0)), new XElement("PrezzoTotale", D(0)));
            }
            else
            {
                var negativa = r.Tipo != TipoRigaFattura.Normale || r.Quantita <= 0;
                linea.Add(new XElement("Quantita", D(negativa ? 1 : r.Quantita, negativa ? 2 : 3)));
                if (!string.IsNullOrWhiteSpace(r.UnitaMisura) && !negativa) linea.Add(new XElement("UnitaMisura", Pulisci(r.UnitaMisura, 10)));
                linea.Add(new XElement("PrezzoUnitario", D(negativa ? r.Importo : r.PrezzoUnitario)));
                if (!negativa && r.ScontoPercento != 0)
                    linea.Add(new XElement("ScontoMaggiorazione", new XElement("Tipo", r.ScontoPercento > 0 ? "SC" : "MG"),
                        new XElement("Percentuale", D(Math.Abs(r.ScontoPercento)))));
                linea.Add(new XElement("PrezzoTotale", D(r.Importo)));
            }
            linea.Add(new XElement("AliquotaIVA", D(r.Percentuale)));
            if (r.Natura is not null) linea.Add(new XElement("Natura", r.Natura));
            beni.Add(linea);
        }
        foreach (var q in riepilogo.PerAliquota)
        {
            var rif = q.Natura is null ? null
                : righeConImporto.Where(r => r.Percentuale == q.Percentuale && r.Natura == q.Natura && r.RiferimentoNormativo is not null)
                    .Select(r => Pulisci(r.RiferimentoNormativo, 100)).FirstOrDefault();
            beni.Add(new XElement("DatiRiepilogo", new XElement("AliquotaIVA", D(q.Percentuale)),
                Opz("Natura", q.Natura), new XElement("ImponibileImporto", D(q.Imponibile)),
                new XElement("Imposta", D(q.Iva)), new XElement("EsigibilitaIVA", "I"), Opz("RiferimentoNormativo", rif)));
        }

        var corpo = new XElement("FatturaElettronicaBody", datiGenerali, beni);
        if (d.Tipo != TipoFattura.NotaCredito && d.Scadenze.Count > 0)
        {
            var pagamento = new XElement("DatiPagamento", new XElement("CondizioniPagamento", d.Scadenze.Count > 1 ? "TP01" : "TP02"));
            foreach (var sc in d.Scadenze)
                pagamento.Add(new XElement("DettaglioPagamento", new XElement("ModalitaPagamento", d.ModalitaPagamento),
                    new XElement("DataScadenzaPagamento", sc.Data.ToString("yyyy-MM-dd", Inv)),
                    new XElement("ImportoPagamento", D(sc.Importo)),
                    d.ModalitaPagamento is "MP05" or "MP12" ? Opz("IBAN", Pulisci(d.Iban)) : null));
            corpo.Add(pagamento);
        }

        var radice = new XElement(p + "FatturaElettronica", new XAttribute("versione", Formato),
            new XAttribute(XNamespace.Xmlns + "ds", ds.NamespaceName), new XAttribute(XNamespace.Xmlns + "p", p.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "xsi", xsi.NamespaceName),
            new XAttribute(xsi + "schemaLocation", $"{Namespace} http://www.fatturapa.gov.it/export/fatturazione/sdi/fatturapa/v1.2/Schema_del_file_xml_FatturaPA_v1.2.xsd"),
            new XElement("FatturaElettronicaHeader", trasmissione, cedente, cessionario), corpo);

        var sbOut = new StringBuilder();
        using (var w = XmlWriter.Create(sbOut, new XmlWriterSettings { OmitXmlDeclaration = false, Indent = true, Encoding = new UTF8Encoding(false) }))
            new XDocument(radice).Save(w);
        return sbOut.ToString().Replace("encoding=\"utf-16\"", "encoding=\"UTF-8\"");
    }

    private static XElement? Opz(string nome, string? valore) => string.IsNullOrEmpty(valore) ? null : new XElement(nome, valore);

    private static XElement Sede(string? via, string? cap, string? comune, string? provincia, string nazione)
        => new("Sede", new XElement("Indirizzo", Pulisci(via, 60)), new XElement("CAP", Pulisci(cap, 5)),
            new XElement("Comune", Pulisci(comune, 60)),
            Opz("Provincia", string.IsNullOrWhiteSpace(provincia) ? null : Pulisci(provincia, 2).ToUpperInvariant()),
            new XElement("Nazione", nazione));

    private static IEnumerable<string> Pezzi(string testo, int lunghezza)
    {
        for (var i = 0; i < testo.Length; i += lunghezza) yield return testo.Substring(i, Math.Min(lunghezza, testo.Length - i));
    }

    public static string CodiceTd(TipoFattura t) => t switch
    {
        TipoFattura.Fattura => "TD01",
        TipoFattura.Acconto => "TD02",
        _ => "TD04",
    };
}
