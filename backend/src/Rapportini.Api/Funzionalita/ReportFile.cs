using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Rapportini.Domain.Entita;

namespace Rapportini.Api.Funzionalita;

public enum FormatoPdf { Dettagliato, Sintetico }

/// <summary>Nomi dei file scaricati: <c>green-sheets_2026-11_Giulia-Verdi.pdf</c>, <c>green-sheets_2026-11.xlsx</c>.</summary>
public static class NomiFile
{
    public static string Pdf(int anno, int mese, string cliente) => $"green-sheets_{anno:0000}-{mese:00}_{Slug(cliente)}.pdf";
    public static string Excel(int anno, int mese) => $"green-sheets_{anno:0000}-{mese:00}.xlsx";

    /// <summary>Senza accenti, solo lettere e cifre separate da un trattino.</summary>
    public static string Slug(string testo)
    {
        var sb = new StringBuilder();
        foreach (var ch in testo.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var s = sb.ToString().Trim('-');
        return s.Length == 0 ? "cliente" : s;
    }
}

/// <summary>PDF A4 del report di un cliente: dettagliato (allegato alla fattura) o sintetico (per attività, senza nomi).</summary>
public static class ReportPdf
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private static string Euro(decimal v) => v.ToString("#,##0.00", It) + " €";
    private static string Num(decimal v) => v.ToString("#,##0.##", It);
    private static string Ore(int minuti) => minuti % 60 == 0 ? $"{minuti / 60} h" : $"{minuti / 60} h {minuti % 60:00}";
    public static string NomeMese(int anno, int mese)
    {
        var s = new DateTime(anno, mese, 1).ToString("MMMM yyyy", It);
        return char.ToUpper(s[0], It) + s[1..];
    }

    public static byte[] Genera(ReportCliente r, FormatoPdf formato, bool nascondiTariffe) => Documento(r, formato, nascondiTariffe).GeneratePdf();

    /// <summary>Il documento QuestPDF: separato da <see cref="Genera"/> perché i test lo rendono in immagini.</summary>
    public static Document Documento(ReportCliente r, FormatoPdf formato, bool nascondiTariffe) => Document.Create(doc => doc.Page(p =>
    {
        p.Size(PageSizes.A4);
        p.Margin(1.5f, Unit.Centimetre);
        p.DefaultTextStyle(t => t.FontSize(9));

        p.Header().Column(c =>
        {
            c.Item().Row(row =>
            {
                row.RelativeItem().Column(az =>
                {
                    az.Item().Text(r.Azienda.RagioneSociale).Bold().FontSize(13);
                    if (r.Azienda.PartitaIva is { } piva) az.Item().Text($"P.IVA {piva}");
                    if (r.Azienda.Sede is { } sede) az.Item().Text(sede);
                });
                row.RelativeItem().AlignRight().Column(t =>
                {
                    t.Item().AlignRight().Text($"Rapportino {NomeMese(r.Anno, r.Mese)}").Bold().FontSize(13);
                    t.Item().AlignRight().Text(formato == FormatoPdf.Dettagliato ? "Dettaglio interventi" : "Riepilogo per attività");
                });
            });
            c.Item().PaddingTop(8).Text(text =>
            {
                text.Span("Cliente: ").SemiBold();
                text.Span(r.Cliente.Nome);
                var fiscali = new[] { r.Cliente.PartitaIva is { } pi ? $"P.IVA {pi}" : null, r.Cliente.CodiceFiscale is { } cf ? $"C.F. {cf}" : null }
                    .Where(x => x is not null);
                if (fiscali.Any()) text.Span(" · " + string.Join(" · ", fiscali));
            });
            c.Item().PaddingVertical(6).LineHorizontal(0.5f);
        });

        p.Content().Column(c =>
        {
            if (r.Canone is not null) Canone(c, r, formato, nascondiTariffe);
            else if (formato == FormatoPdf.Dettagliato) Dettagliato(c, r, nascondiTariffe);
            else Sintetico(c, r);
            Totali(c, r);
        });

        p.Footer().Row(row =>
        {
            row.RelativeItem().Text(r.Provvisorio ? "PROVVISORIO · mese non chiuso" : "").Bold().FontColor(Colors.Red.Darken2);
            row.RelativeItem().AlignRight().Text(t =>
            {
                t.Span("Pagina ");
                t.CurrentPageNumber();
                t.Span(" di ");
                t.TotalPages();
            });
        });
    }));

    private static void Dettagliato(ColumnDescriptor c, ReportCliente r, bool nascondiTariffe)
    {
        foreach (var s in r.Indirizzi)
        {
            c.Item().PaddingTop(10).Text((s.Etichetta is null ? "" : s.Etichetta + " · ") + s.Indirizzo).Bold().FontSize(11);
            c.Item().Table(t =>
            {
                t.ColumnsDefinition(d =>
                {
                    d.ConstantColumn(55); d.RelativeColumn(2); d.RelativeColumn(4); d.RelativeColumn(1.4f); d.RelativeColumn(1.4f); d.RelativeColumn(1.4f);
                });
                t.Header(h =>
                {
                    foreach (var titolo in new[] { "Data", "Dipendente", "Voce", "Quantità", nascondiTariffe ? "" : "Prezzo", "Importo" })
                        h.Cell().BorderBottom(0.5f).PaddingBottom(2).Text(titolo).SemiBold();
                });
                foreach (var i in s.Interventi)
                {
                    var prima = true;
                    void Riga(string voce, string quantita, string prezzo, decimal importo)
                    {
                        t.Cell().PaddingTop(prima ? 4 : 0).Text(prima ? i.Data.ToString("dd/MM", It) : "");
                        t.Cell().PaddingTop(prima ? 4 : 0).Text(prima ? i.Dipendente : "");
                        t.Cell().PaddingTop(prima ? 4 : 0).Text(voce);
                        t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(quantita);
                        t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(prezzo);
                        t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(Euro(importo));
                        prima = false;
                    }
                    foreach (var a in i.Attivita)
                        Riga(a.Descrizione is null ? a.Attivita : $"{a.Attivita} ({a.Descrizione})", Ore(a.Minuti),
                            nascondiTariffe ? "" : Euro(a.Tariffa) + "/h", a.Importo);
                    foreach (var u in i.Attrezzature)
                        Riga(u.Attrezzatura, $"{Num(u.Quantita)} {u.Unita}", Euro(u.Costo), u.Importo);
                    if (i.Trasferta is { } tr)
                        Riga($"Trasferta ({tr.Mezzo})", tr.Km is { } km ? $"{Num(km)} km" : "—",
                            tr.CostoKm is { } ck ? Euro(ck) + "/km" : "", tr.Importo);
                }
                t.Cell().ColumnSpan(5).BorderTop(0.5f).PaddingTop(2).AlignRight().Text($"Subtotale ({Ore(s.Minuti)})").SemiBold();
                t.Cell().BorderTop(0.5f).PaddingTop(2).AlignRight().Text(Euro(s.Subtotale)).SemiBold();
            });
        }

        c.Item().PaddingTop(14).Row(row =>
        {
            row.RelativeItem().Element(e => Riepilogo(e, "Ore per attività", r.PerAttivita, true));
            row.ConstantItem(20);
            row.RelativeItem().Element(e => Riepilogo(e, "Ore per dipendente", r.PerDipendente, !nascondiTariffe));
        });
    }

    private static bool HaCompresi(InterventoReport i) => i.Attivita.Any(a => a.Compresa) || i.Attrezzature.Any(u => u.Compreso)
        || i.Trasferta is { Compresa: true };
    private static bool HaExtra(InterventoReport i) => i.Attivita.Any(a => !a.Compresa) || i.Attrezzature.Any(u => !u.Compreso)
        || i.Trasferta is { Compresa: false };

    /// <summary>
    /// Cliente a canone: canone mensile, interventi compresi (solo date, persone, attività e ore: nessun importo, né il
    /// valore a consuntivo) ed "Extra canone" con importi.
    /// </summary>
    private static void Canone(ColumnDescriptor c, ReportCliente r, FormatoPdf formato, bool nascondiTariffe)
    {
        var k = r.Canone!;
        c.Item().PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text($"Canone mensile · {NomeMese(r.Anno, r.Mese)}").Bold().FontSize(11);
            row.ConstantItem(100).AlignRight().Text(Euro(k.Importo)).Bold().FontSize(11);
        });
        var comprende = new List<string>();
        if (k.AttivitaComprese.Count > 0) comprende.Add(string.Join(", ", k.AttivitaComprese));
        if (k.ComprendeTrasferte) comprende.Add("trasferte");
        if (k.ComprendeAttrezzature) comprende.Add("attrezzature e materiali");
        if (comprende.Count > 0) c.Item().Text("Comprende: " + string.Join(" · ", comprende)).FontColor(Colors.Grey.Darken2);

        var interventi = r.Indirizzi.SelectMany(s => s.Interventi).ToList();
        c.Item().PaddingTop(12).Text("Interventi compresi nel canone").Bold().FontSize(11);
        if (!interventi.Any(HaCompresi)) c.Item().Text("Nessun intervento compreso nel mese.").FontColor(Colors.Grey.Darken2);
        else if (formato == FormatoPdf.Dettagliato) CompresiDettagliati(c, r);
        else c.Item().Element(e => Riepilogo(e, "Ore per attività", r.PerAttivita.Where(v => v.Compresa).ToList(), false));

        c.Item().PaddingTop(12).Text("Extra canone").Bold().FontSize(11);
        if (!interventi.Any(HaExtra)) c.Item().Text("Nessun lavoro extra nel mese.").FontColor(Colors.Grey.Darken2);
        else if (formato == FormatoPdf.Dettagliato) ExtraDettagliati(c, r, nascondiTariffe);
        else
        {
            if (r.PerAttivita.Any(v => !v.Compresa))
                c.Item().PaddingTop(4).Element(e => Riepilogo(e, "Manodopera per attività", r.PerAttivita.Where(v => !v.Compresa).ToList(), true));
            AttrezzatureETrasferte(c, interventi);
        }
    }

    private static void CompresiDettagliati(ColumnDescriptor c, ReportCliente r)
    {
        foreach (var s in r.Indirizzi)
        {
            var interventi = s.Interventi.Where(HaCompresi).ToList();
            if (interventi.Count == 0) continue;
            if (r.Indirizzi.Count > 1)
                c.Item().PaddingTop(6).Text((s.Etichetta is null ? "" : s.Etichetta + " · ") + s.Indirizzo).SemiBold();
            c.Item().Table(t =>
            {
                t.ColumnsDefinition(d => { d.ConstantColumn(55); d.RelativeColumn(2); d.RelativeColumn(4); d.RelativeColumn(1.4f); });
                t.Header(h =>
                {
                    foreach (var titolo in new[] { "Data", "Dipendente", "Voce", "Quantità" })
                        h.Cell().BorderBottom(0.5f).PaddingBottom(2).Text(titolo).SemiBold();
                });
                foreach (var i in interventi)
                {
                    var prima = true;
                    void Riga(string voce, string quantita)
                    {
                        t.Cell().PaddingTop(prima ? 4 : 0).Text(prima ? i.Data.ToString("dd/MM", It) : "");
                        t.Cell().PaddingTop(prima ? 4 : 0).Text(prima ? i.Dipendente : "");
                        t.Cell().PaddingTop(prima ? 4 : 0).Text(voce);
                        t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(quantita);
                        prima = false;
                    }
                    foreach (var a in i.Attivita.Where(a => a.Compresa))
                        Riga(a.Descrizione is null ? a.Attivita : $"{a.Attivita} ({a.Descrizione})", Ore(a.Minuti));
                    foreach (var u in i.Attrezzature.Where(u => u.Compreso))
                        Riga(u.Attrezzatura, $"{Num(u.Quantita)} {u.Unita}");
                    if (i.Trasferta is { Compresa: true } tr)
                        Riga($"Trasferta ({tr.Mezzo})", tr.Km is { } km ? $"{Num(km)} km" : "—");
                }
            });
        }
    }

    private static void ExtraDettagliati(ColumnDescriptor c, ReportCliente r, bool nascondiTariffe)
    {
        c.Item().Table(t =>
        {
            t.ColumnsDefinition(d =>
            {
                d.ConstantColumn(55); d.RelativeColumn(2); d.RelativeColumn(4); d.RelativeColumn(1.4f); d.RelativeColumn(1.4f); d.RelativeColumn(1.4f);
            });
            t.Header(h =>
            {
                foreach (var titolo in new[] { "Data", "Dipendente", "Voce", "Quantità", nascondiTariffe ? "" : "Prezzo", "Importo" })
                    h.Cell().BorderBottom(0.5f).PaddingBottom(2).Text(titolo).SemiBold();
            });
            foreach (var i in r.Indirizzi.SelectMany(s => s.Interventi).Where(HaExtra))
            {
                var prima = true;
                void Riga(string voce, string quantita, string prezzo, decimal importo)
                {
                    t.Cell().PaddingTop(prima ? 4 : 0).Text(prima ? i.Data.ToString("dd/MM", It) : "");
                    t.Cell().PaddingTop(prima ? 4 : 0).Text(prima ? i.Dipendente : "");
                    t.Cell().PaddingTop(prima ? 4 : 0).Text(voce);
                    t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(quantita);
                    t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(prezzo);
                    t.Cell().PaddingTop(prima ? 4 : 0).AlignRight().Text(Euro(importo));
                    prima = false;
                }
                foreach (var a in i.Attivita.Where(a => !a.Compresa))
                    Riga(a.Descrizione is null ? a.Attivita : $"{a.Attivita} ({a.Descrizione})", Ore(a.Minuti),
                        nascondiTariffe ? "" : Euro(a.Tariffa) + "/h", a.Importo);
                foreach (var u in i.Attrezzature.Where(u => !u.Compreso))
                    Riga(u.Attrezzatura, $"{Num(u.Quantita)} {u.Unita}", Euro(u.Costo), u.Importo);
                if (i.Trasferta is { Compresa: false } tr)
                    Riga($"Trasferta ({tr.Mezzo})", tr.Km is { } km ? $"{Num(km)} km" : "—",
                        tr.CostoKm is { } ck ? Euro(ck) + "/km" : "", tr.Importo);
            }
            t.Cell().ColumnSpan(5).BorderTop(0.5f).PaddingTop(2).AlignRight().Text("Totale extra canone").SemiBold();
            t.Cell().BorderTop(0.5f).PaddingTop(2).AlignRight().Text(Euro(r.Canone!.Extra)).SemiBold();
        });
    }

    private static void Sintetico(ColumnDescriptor c, ReportCliente r)
    {
        var interventi = r.Indirizzi.SelectMany(s => s.Interventi).ToList();
        c.Item().PaddingTop(10).Element(e => Riepilogo(e, "Manodopera per attività", r.PerAttivita, true));
        AttrezzatureETrasferte(c, interventi);
    }

    /// <summary>Attrezzature e trasferte da addebitare (quelle comprese nel canone non compaiono).</summary>
    private static void AttrezzatureETrasferte(ColumnDescriptor c, List<InterventoReport> interventi)
    {

        var attrezzature = interventi.SelectMany(i => i.Attrezzature.Where(u => !u.Compreso)).GroupBy(u => (u.Attrezzatura, u.Unita))
            .Select(g => (g.Key.Attrezzatura, g.Key.Unita, Quantita: g.Sum(u => u.Quantita), Importo: g.Sum(u => u.Importo)))
            .OrderBy(x => x.Attrezzatura).ToList();
        if (attrezzature.Count > 0)
            c.Item().PaddingTop(10).Table(t =>
            {
                t.ColumnsDefinition(d => { d.RelativeColumn(4); d.RelativeColumn(2); d.RelativeColumn(2); });
                t.Header(h =>
                {
                    h.Cell().BorderBottom(0.5f).Text("Attrezzature e materiali").SemiBold();
                    h.Cell().BorderBottom(0.5f).AlignRight().Text("Quantità").SemiBold();
                    h.Cell().BorderBottom(0.5f).AlignRight().Text("Importo").SemiBold();
                });
                foreach (var x in attrezzature)
                {
                    t.Cell().Text(x.Attrezzatura);
                    t.Cell().AlignRight().Text($"{Num(x.Quantita)} {x.Unita}");
                    t.Cell().AlignRight().Text(Euro(x.Importo));
                }
            });

        var trasferte = interventi.Where(i => i.Trasferta is { Compresa: false }).Select(i => i.Trasferta!).ToList();
        if (trasferte.Count > 0)
            c.Item().PaddingTop(10).Text(
                $"Trasferte: {trasferte.Count} · {Num(trasferte.Sum(x => x.Km ?? 0))} km · {Euro(trasferte.Sum(x => x.Importo))}");
    }

    private static void Riepilogo(IContainer e, string titolo, List<RiepilogoVoceReport> voci, bool conImporto) => e.Table(t =>
    {
        t.ColumnsDefinition(d => { d.RelativeColumn(3); d.RelativeColumn(1.5f); d.RelativeColumn(2); });
        t.Header(h =>
        {
            h.Cell().BorderBottom(0.5f).Text(titolo).SemiBold();
            h.Cell().BorderBottom(0.5f).AlignRight().Text("Ore").SemiBold();
            h.Cell().BorderBottom(0.5f).AlignRight().Text(conImporto ? "Importo" : "").SemiBold();
        });
        foreach (var v in voci)
        {
            t.Cell().Text(v.Voce);
            t.Cell().AlignRight().Text(Ore(v.Minuti));
            t.Cell().AlignRight().Text(conImporto ? Euro(v.Importo) : "");
        }
    });

    private static void Totali(ColumnDescriptor c, ReportCliente r) => c.Item().PaddingTop(14).AlignRight().Width(220).Table(t =>
    {
        t.ColumnsDefinition(d => { d.RelativeColumn(3); d.RelativeColumn(2); });
        void Riga(string voce, string valore, bool grassetto = false)
        {
            var a = t.Cell().Text(voce);
            var b = t.Cell().AlignRight().Text(valore);
            if (grassetto) { a.Bold(); b.Bold(); }
        }
        Riga("Ore totali", Ore(r.Minuti));
        if (r.Canone is { } k)
        {
            Riga("Canone mensile", Euro(k.Importo));
            Riga("Extra canone", Euro(k.Extra));
        }
        else
        {
            Riga("Manodopera", Euro(r.Manodopera));
            Riga("Attrezzature e materiali", Euro(r.Attrezzature));
            Riga("Trasferte", Euro(r.Trasferte));
        }
        Riga("Imponibile", Euro(r.Imponibile), true);
        Riga($"IVA {Num(r.AliquotaIva)}%", Euro(r.Iva));
        Riga("Totale", Euro(r.Totale), true);
    });
}

/// <summary>Excel del mese: "Riepilogo" (una riga per cliente) e "Dettaglio" (una riga per voce), importi come numeri.</summary>
public static class ReportExcel
{
    private const string FormatoEuro = "#,##0.00 €";
    private static XLCellValue T(string? s) => s is null ? Blank.Value : s;

    public static byte[] Genera(int anno, int mese, List<ReportCliente> report)
    {
        using var wb = new XLWorkbook();

        var r = wb.AddWorksheet("Riepilogo");
        string[] titoli = ["Cliente", "Tipo", "P.IVA", "Codice fiscale", "Codice SDI", "PEC", "Ore", "Manodopera", "Attrezzature",
            "Trasferte", "Imponibile", "Aliquota IVA", "IVA", "Totale", "Fatturazione", "Numero fattura", "Data fattura",
            "Canone", "Extra canone", "Valore compreso a consuntivo"];
        for (var n = 0; n < titoli.Length; n++) r.Cell(1, n + 1).Value = titoli[n];
        var riga = 2;
        foreach (var c in report)
        {
            var f = c.Fatturazione;
            XLCellValue[] valori = [c.Cliente.Nome, c.Cliente.Tipo.ToString(), T(c.Cliente.PartitaIva), T(c.Cliente.CodiceFiscale),
                T(c.Cliente.CodiceSdi), T(c.Cliente.Pec), Math.Round(c.Minuti / 60m, 2), c.Manodopera, c.Attrezzature, c.Trasferte,
                c.Imponibile, c.AliquotaIva, c.Iva, c.Totale, f.Stato.ToString(), T(f.NumeroFattura),
                f.DataFattura is { } df ? df.ToDateTime(TimeOnly.MinValue) : Blank.Value,
                c.Canone is { } k ? k.Importo : Blank.Value, c.Canone is { } k2 ? k2.Extra : Blank.Value,
                c.Canone is { } k3 ? k3.ValoreConsuntivoCompreso : Blank.Value];
            for (var n = 0; n < valori.Length; n++) r.Cell(riga, n + 1).Value = valori[n];
            riga++;
        }
        r.Cell(riga, 1).Value = "Totale";
        r.Cell(riga, 7).Value = Math.Round(report.Sum(c => c.Minuti) / 60m, 2);
        r.Cell(riga, 8).Value = report.Sum(c => c.Manodopera);
        r.Cell(riga, 9).Value = report.Sum(c => c.Attrezzature);
        r.Cell(riga, 10).Value = report.Sum(c => c.Trasferte);
        r.Cell(riga, 11).Value = report.Sum(c => c.Imponibile);
        r.Cell(riga, 13).Value = report.Sum(c => c.Iva);
        r.Cell(riga, 14).Value = report.Sum(c => c.Totale);
        r.Cell(riga, 18).Value = report.Sum(c => c.Canone?.Importo ?? 0);
        r.Cell(riga, 19).Value = report.Sum(c => c.Canone?.Extra ?? 0);
        r.Cell(riga, 20).Value = report.Sum(c => c.Canone?.ValoreConsuntivoCompreso ?? 0);
        r.Row(riga).Style.Font.Bold = true;
        r.Range(2, 8, riga, 11).Style.NumberFormat.Format = FormatoEuro;
        r.Range(2, 13, riga, 14).Style.NumberFormat.Format = FormatoEuro;
        r.Column(7).Style.NumberFormat.Format = "0.00";
        r.Column(17).Style.DateFormat.Format = "dd/mm/yyyy";
        r.Range(2, 18, riga, 20).Style.NumberFormat.Format = FormatoEuro;
        Intestazione(r, titoli.Length);

        var d = wb.AddWorksheet("Dettaglio");
        string[] colonne = ["Data", "Cliente", "Indirizzo", "Dipendente", "Tipo voce", "Voce", "Quantità", "Unità", "Prezzo", "Importo", "Compresa nel canone"];
        for (var n = 0; n < colonne.Length; n++) d.Cell(1, n + 1).Value = colonne[n];
        riga = 2;
        void Voce(InterventoReport i, ReportCliente c, SezioneIndirizzoReport s, string tipo, string voce, decimal? quantita,
            string unita, decimal? prezzo, decimal importo, bool compresa)
        {
            XLCellValue[] v = [i.Data.ToDateTime(TimeOnly.MinValue), c.Cliente.Nome,
                (s.Etichetta is null ? "" : s.Etichetta + " · ") + s.Indirizzo, i.Dipendente, tipo, voce,
                quantita is { } q ? q : Blank.Value, unita, prezzo is { } p ? p : Blank.Value, importo,
                c.Canone is null ? Blank.Value : compresa ? "Sì" : "No"];
            for (var n = 0; n < v.Length; n++) d.Cell(riga, n + 1).Value = v[n];
            riga++;
        }
        foreach (var c in report)
            foreach (var s in c.Indirizzi)
                foreach (var i in s.Interventi)
                {
                    foreach (var a in i.Attivita)
                        Voce(i, c, s, "Attività", a.Descrizione is null ? a.Attivita : $"{a.Attivita} ({a.Descrizione})",
                            Math.Round(a.Minuti / 60m, 2), "h", a.Tariffa, a.Importo, a.Compresa);
                    foreach (var u in i.Attrezzature)
                        Voce(i, c, s, "Attrezzatura", u.Attrezzatura, u.Quantita, u.Unita, u.Costo, u.Importo, u.Compreso);
                    if (i.Trasferta is { } t)
                        Voce(i, c, s, "Trasferta", t.Mezzo, t.Km, "km", t.CostoKm, t.Importo, t.Compresa);
                }
        d.Column(1).Style.DateFormat.Format = "dd/mm/yyyy";
        d.Column(9).Style.NumberFormat.Format = FormatoEuro;
        d.Column(10).Style.NumberFormat.Format = FormatoEuro;
        Intestazione(d, colonne.Length);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void Intestazione(IXLWorksheet ws, int colonne)
    {
        ws.Row(1).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.Range(1, 1, 1, colonne).SetAutoFilter();
        ws.Columns().AdjustToContents();
    }
}
