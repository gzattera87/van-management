using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Allestimenti.Domain.Pdf;

namespace Allestimenti.Infrastructure.Pdf;

/// <summary>
/// QuestPDF con licenza Community: gratuita solo sotto 1 milione di dollari di fatturato annuo dell'azienda che la usa.
/// </summary>
public sealed class GeneratorePdfQuestPdf : IGeneratorePdf
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private const string Grigio = "#666666";
    private const string Linea = "#cccccc";

    static GeneratorePdfQuestPdf() => QuestPDF.Settings.License = LicenseType.Community;

    private static string Euro(decimal v) => v.ToString("#,##0.00 €", It);
    private static string Numero(decimal v) => v.ToString("#,##0.###", It);
    private static string Data(DateOnly d) => d.ToString("dd/MM/yyyy", It);

    public byte[] Preventivo(DocumentoPreventivo d) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(36);
        pagina.DefaultTextStyle(t => t.FontSize(9));

        if (d.Bozza)
            pagina.Foreground().AlignCenter().AlignMiddle().Rotate(-45)
                .Text("BOZZA").FontSize(110).Bold().FontColor("#33999999");

        pagina.Header().Element(c => Intestazione(c, d));
        pagina.Content().PaddingTop(12).Column(col =>
        {
            col.Spacing(10);
            col.Item().Text(d.Oggetto).FontSize(12).Bold();

            foreach (var sezione in d.Sezioni) col.Item().Element(c => Sezione(c, sezione, d.Rapido));
            col.Item().Element(c => Totali(c, d));

            if (d.Opzioni.Count > 0)
            {
                col.Item().PaddingTop(6).Text("Opzioni (non comprese nel totale)").FontSize(11).Bold();
                if (d.ScontoPercento > 0)
                    col.Item().Text($"Importi IVA esclusa; si applica lo sconto del {Numero(d.ScontoPercento)}%.")
                        .FontColor(Grigio);
                foreach (var opzione in d.Opzioni) col.Item().Element(c => Sezione(c, opzione, false));
            }

            // Condizione, modalità e altri accordi scritti a mano; un preventivo vecchio ha solo questi ultimi.
            var pagamento = string.Join("\n", new[]
            {
                d.CondizioneDescrizione, d.ModalitaNome is null ? null : $"Modalità: {d.ModalitaNome}", d.CondizioniPagamento,
            }.Where(t => !string.IsNullOrWhiteSpace(t)));
            Paragrafo(col, "Condizioni di pagamento", pagamento.Length == 0 ? null : pagamento);
            Paragrafo(col, "Note", d.Note);
            Paragrafo(col, "IBAN", d.Iban);

            col.Item().PaddingTop(24).Row(r =>
            {
                r.RelativeItem();
                r.ConstantItem(220).BorderTop(0.5f).BorderColor(Linea).PaddingTop(3)
                    .Text("Data e firma per accettazione").FontColor(Grigio);
            });
        });
        pagina.Footer().Column(col =>
        {
            if (d.PiePagina is { } pie) col.Item().Text(pie).FontSize(7).FontColor(Grigio);
            col.Item().AlignRight().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7).FontColor(Grigio));
                t.Span("Pagina ");
                t.CurrentPageNumber();
                t.Span(" di ");
                t.TotalPages();
            });
        });
    })).GeneratePdf();

    public byte[] ConfermaOrdine(DocumentoConfermaOrdine d) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(36);
        pagina.DefaultTextStyle(t => t.FontSize(9));

        pagina.Header().Column(col =>
        {
            col.Item().Row(r =>
            {
                r.RelativeItem().Column(azienda =>
                {
                    if (d.Azienda.Logo is { } logo) azienda.Item().Height(48).Width(160).Image(logo).FitArea();
                    azienda.Item().Text(d.Azienda.Nome).FontSize(12).Bold();
                    foreach (var riga in d.Azienda.Righe) azienda.Item().Text(riga).FontColor(Grigio);
                });
                r.ConstantItem(200).AlignRight().Column(doc =>
                {
                    doc.Item().AlignRight().Text($"Conferma d'ordine {d.Numero}").FontSize(14).Bold();
                    doc.Item().AlignRight().Text($"Data {Data(d.Data)}");
                });
            });
            col.Item().PaddingTop(10).Row(r =>
            {
                r.RelativeItem().Column(v =>
                {
                    if (d.Veicolo is not { } veicolo) return;
                    v.Item().Text("Veicolo").FontColor(Grigio);
                    v.Item().Text(veicolo);
                });
                r.ConstantItem(240).Column(cliente =>
                {
                    cliente.Item().Text("Spettabile").FontColor(Grigio);
                    cliente.Item().Text(d.Destinatario).Bold();
                    foreach (var riga in d.RigheDestinatario) cliente.Item().Text(riga);
                });
            });
            col.Item().PaddingTop(8).LineHorizontal(0.5f).LineColor(Linea);
        });
        pagina.Content().PaddingTop(12).Column(col =>
        {
            col.Spacing(10);
            col.Item().Text(d.Titolo).FontSize(12).Bold();

            if (d.ArrivoPrevisto is not null || d.ConsegnaPrevista is not null)
                col.Item().Text(t =>
                {
                    if (d.ArrivoPrevisto is { } arrivo) t.Span($"Arrivo previsto: {Data(arrivo)}   ");
                    if (d.ConsegnaPrevista is { } consegna) t.Span($"Consegna prevista: {Data(consegna)}");
                });

            col.Item().Table(t =>
            {
                t.ColumnsDefinition(k =>
                {
                    k.RelativeColumn();
                    k.ConstantColumn(34);
                    k.ConstantColumn(50);
                    k.ConstantColumn(80);
                });
                t.Header(h =>
                {
                    Titolo(h.Cell(), "Lavori", false);
                    Titolo(h.Cell(), "U.M.", false);
                    Titolo(h.Cell(), "Q.tà", true);
                    Titolo(h.Cell(), "Importo", true);
                });
                foreach (var riga in d.Lavori)
                {
                    Cella(t.Cell()).Text(riga.Descrizione);
                    Cella(t.Cell()).Text(riga.Unita ?? "");
                    Cella(t.Cell()).AlignRight().Text(Numero(riga.Quantita));
                    Cella(t.Cell()).AlignRight().Text(Euro(riga.Importo));
                }
            });

            col.Item().ShowEntire().Row(r =>
            {
                r.RelativeItem();
                r.ConstantItem(260).Column(tot =>
                {
                    void Voce(string nome, decimal valore, bool forte = false) => tot.Item().Row(x =>
                    {
                        var stile = TextStyle.Default.FontSize(forte ? 12 : 9);
                        if (forte) stile = stile.Bold();
                        x.RelativeItem().Text(nome).Style(stile);
                        x.ConstantItem(90).AlignRight().Text(Euro(valore)).Style(stile);
                    });
                    // Se i lavori elencati non sommano all'imponibile (sconto del preventivo) la differenza è mostrata.
                    var lordo = d.Lavori.Sum(l => l.Importo);
                    if (lordo != d.Imponibile)
                    {
                        Voce("Totale lavori", lordo);
                        Voce("Sconto", d.Imponibile - lordo);
                    }
                    Voce("Imponibile", d.Imponibile);
                    Voce("IVA", d.Iva);
                    tot.Item().PaddingVertical(2).LineHorizontal(0.8f).LineColor(Grigio);
                    Voce("Totale", d.Totale, forte: true);
                });
            });

            if (d.Acconti.Count > 0)
            {
                col.Item().Text("Acconti (IVA esclusa)").FontSize(10).Bold();
                foreach (var acconto in d.Acconti)
                    col.Item().Row(x =>
                    {
                        x.RelativeItem().Text($"{acconto.Descrizione} · {acconto.Scadenza}");
                        x.ConstantItem(90).AlignRight().Text(Euro(acconto.Importo));
                    });
                col.Item().Row(x =>
                {
                    x.RelativeItem().Text("Saldo (IVA esclusa)").Bold();
                    x.ConstantItem(90).AlignRight().Text(Euro(d.Saldo)).Bold();
                });
            }
            Paragrafo(col, "IBAN", d.Iban);
        });
        pagina.Footer().Column(col =>
        {
            if (d.PiePagina is { } pie) col.Item().Text(pie).FontSize(7).FontColor(Grigio);
            col.Item().AlignRight().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7).FontColor(Grigio));
                t.Span("Pagina ");
                t.CurrentPageNumber();
                t.Span(" di ");
                t.TotalPages();
            });
        });
    })).GeneratePdf();

    public const string DicituraCortesia =
        "Copia di cortesia priva di valore fiscale. L'originale è il file XML trasmesso tramite il Sistema di Interscambio.";

    public byte[] Fattura(DocumentoFattura d) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(36);
        pagina.DefaultTextStyle(t => t.FontSize(9));

        pagina.Header().Column(col =>
        {
            col.Item().Row(r =>
            {
                r.RelativeItem().Column(azienda =>
                {
                    if (d.Azienda.Logo is { } logo) azienda.Item().Height(48).Width(160).Image(logo).FitArea();
                    azienda.Item().Text(d.Azienda.Nome).FontSize(12).Bold();
                    foreach (var riga in d.Azienda.Righe) azienda.Item().Text(riga).FontColor(Grigio);
                });
                r.ConstantItem(200).AlignRight().Column(doc =>
                {
                    doc.Item().AlignRight().Text($"{d.Titolo} {d.Numero}").FontSize(14).Bold();
                    doc.Item().AlignRight().Text($"Data {Data(d.Data)}");
                });
            });
            col.Item().PaddingTop(10).Row(r =>
            {
                r.RelativeItem();
                r.ConstantItem(240).Column(cliente =>
                {
                    cliente.Item().Text("Spettabile").FontColor(Grigio);
                    cliente.Item().Text(d.Destinatario).Bold();
                    foreach (var riga in d.RigheDestinatario) cliente.Item().Text(riga);
                });
            });
            col.Item().PaddingTop(8).LineHorizontal(0.5f).LineColor(Linea);
        });
        pagina.Content().PaddingTop(12).Column(col =>
        {
            col.Spacing(10);
            col.Item().Text(DicituraCortesia).Italic().FontColor(Grigio);
            if (!string.IsNullOrWhiteSpace(d.Causale)) col.Item().Text(d.Causale).FontSize(11).Bold();
            foreach (var c in d.Collegati) col.Item().Text($"{c.Descrizione}: fattura {c.Numero} del {Data(c.Data)}").FontColor(Grigio);

            col.Item().Table(t =>
            {
                t.ColumnsDefinition(k =>
                {
                    k.RelativeColumn();
                    k.ConstantColumn(28);
                    k.ConstantColumn(40);
                    k.ConstantColumn(68);
                    k.ConstantColumn(34);
                    k.ConstantColumn(30);
                    k.ConstantColumn(72);
                });
                t.Header(h =>
                {
                    Titolo(h.Cell(), "Descrizione", false);
                    Titolo(h.Cell(), "U.M.", false);
                    Titolo(h.Cell(), "Q.tà", true);
                    Titolo(h.Cell(), "Prezzo", true);
                    Titolo(h.Cell(), "Sc. %", true);
                    Titolo(h.Cell(), "IVA", true);
                    Titolo(h.Cell(), "Importo", true);
                });
                foreach (var riga in d.Righe)
                {
                    if (riga.Descrittiva)
                    {
                        Cella(t.Cell().ColumnSpan(7)).Text(riga.Descrizione).Italic().FontColor(Grigio);
                        continue;
                    }
                    Cella(t.Cell()).Text(riga.Descrizione);
                    Cella(t.Cell()).Text(riga.Unita ?? "");
                    Cella(t.Cell()).AlignRight().Text(Numero(riga.Quantita));
                    Cella(t.Cell()).AlignRight().Text(Euro(riga.PrezzoUnitario));
                    Cella(t.Cell()).AlignRight().Text(riga.ScontoPercento == 0 ? "" : Numero(riga.ScontoPercento));
                    Cella(t.Cell()).AlignRight().Text(Numero(riga.PercentualeIva) + "%");
                    Cella(t.Cell()).AlignRight().Text(Euro(riga.Importo));
                }
            });

            col.Item().ShowEntire().Row(r =>
            {
                r.RelativeItem();
                r.ConstantItem(260).Column(tot =>
                {
                    void Voce(string nome, decimal valore, bool forte = false) => tot.Item().Row(x =>
                    {
                        var stile = TextStyle.Default.FontSize(forte ? 12 : 9);
                        if (forte) stile = stile.Bold();
                        x.RelativeItem().Text(nome).Style(stile);
                        x.ConstantItem(90).AlignRight().Text(Euro(valore)).Style(stile);
                    });
                    Voce("Imponibile", d.Imponibile);
                    foreach (var iva in d.Riepilogo)
                        Voce(iva.Natura is null
                            ? $"IVA {Numero(iva.Percentuale)}% su {Euro(iva.Imponibile)}"
                            : $"IVA {Numero(iva.Percentuale)}% ({iva.Natura}) su {Euro(iva.Imponibile)}", iva.Iva);
                    tot.Item().PaddingVertical(2).LineHorizontal(0.8f).LineColor(Grigio);
                    Voce("Totale", d.Totale, forte: true);
                    foreach (var riferimento in d.Riepilogo.Select(x => x.Riferimento).OfType<string>().Distinct())
                        tot.Item().PaddingTop(2).Text(riferimento).FontSize(7).FontColor(Grigio);
                });
            });

            if (d.BolloVirtuale) col.Item().Text("Imposta di bollo assolta in modo virtuale.").FontColor(Grigio);
            if (d.Scadenze.Count > 0)
            {
                col.Item().Text("Pagamento").FontColor(Grigio);
                foreach (var s in d.Scadenze)
                    col.Item().Row(x =>
                    {
                        x.RelativeItem().Text($"{d.ModalitaPagamento} · entro il {Data(s.Data)}");
                        x.ConstantItem(90).AlignRight().Text(Euro(s.Importo));
                    });
            }
            Paragrafo(col, "IBAN", d.Iban);
            Paragrafo(col, "Note", d.Note);
        });
        pagina.Footer().Column(col =>
        {
            if (d.PiePagina is { } pie) col.Item().Text(pie).FontSize(7).FontColor(Grigio);
            col.Item().AlignRight().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7).FontColor(Grigio));
                t.Span("Pagina ");
                t.CurrentPageNumber();
                t.Span(" di ");
                t.TotalPages();
            });
        });
    })).GeneratePdf();

    public byte[] OrdineFornitore(DocumentoOrdineFornitore d) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(36);
        pagina.DefaultTextStyle(t => t.FontSize(9));

        pagina.Header().Column(col =>
        {
            col.Item().Row(r =>
            {
                r.RelativeItem().Column(azienda =>
                {
                    if (d.Azienda.Logo is { } logo) azienda.Item().Height(48).Width(160).Image(logo).FitArea();
                    azienda.Item().Text(d.Azienda.Nome).FontSize(12).Bold();
                    foreach (var riga in d.Azienda.Righe) azienda.Item().Text(riga).FontColor(Grigio);
                });
                r.ConstantItem(200).AlignRight().Column(doc =>
                {
                    doc.Item().AlignRight().Text($"Ordine {d.Numero}").FontSize(14).Bold();
                    doc.Item().AlignRight().Text($"Data {Data(d.Data)}");
                    if (d.ConsegnaPrevista is { } consegna)
                        doc.Item().AlignRight().Text($"Consegna richiesta {Data(consegna)}");
                    if (d.Bozza) doc.Item().AlignRight().Text("BOZZA").FontSize(14).Bold().FontColor(Grigio);
                });
            });
            col.Item().PaddingTop(10).Row(r =>
            {
                r.RelativeItem();
                r.ConstantItem(240).Column(fornitore =>
                {
                    fornitore.Item().Text("Spettabile").FontColor(Grigio);
                    fornitore.Item().Text(d.Destinatario).Bold();
                    foreach (var riga in d.RigheDestinatario) fornitore.Item().Text(riga);
                });
            });
            col.Item().PaddingTop(8).LineHorizontal(0.5f).LineColor(Linea);
        });
        pagina.Content().PaddingTop(12).Column(col =>
        {
            col.Spacing(10);
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(k =>
                {
                    k.ConstantColumn(70);
                    k.RelativeColumn();
                    k.ConstantColumn(28);
                    k.ConstantColumn(40);
                    k.ConstantColumn(68);
                    k.ConstantColumn(34);
                    k.ConstantColumn(72);
                });
                t.Header(h =>
                {
                    Titolo(h.Cell(), "Vostro codice", false);
                    Titolo(h.Cell(), "Descrizione", false);
                    Titolo(h.Cell(), "U.M.", false);
                    Titolo(h.Cell(), "Q.tà", true);
                    Titolo(h.Cell(), "Prezzo", true);
                    Titolo(h.Cell(), "Sc. %", true);
                    Titolo(h.Cell(), "Importo", true);
                });
                foreach (var riga in d.Righe)
                {
                    Cella(t.Cell()).Text(riga.CodiceFornitore ?? "");
                    Cella(t.Cell()).Text(riga.Descrizione);
                    Cella(t.Cell()).Text(riga.Unita ?? "");
                    Cella(t.Cell()).AlignRight().Text(Numero(riga.Quantita));
                    Cella(t.Cell()).AlignRight().Text(Euro(riga.PrezzoUnitario));
                    Cella(t.Cell()).AlignRight().Text(riga.ScontoPercento == 0 ? "" : Numero(riga.ScontoPercento));
                    Cella(t.Cell()).AlignRight().Text(Euro(riga.Importo));
                }
            });
            col.Item().AlignRight().Text($"Totale (IVA esclusa): {Euro(d.Totale)}").FontSize(12).Bold();
            Paragrafo(col, "Note", d.Note);
        });
        pagina.Footer().Column(col =>
        {
            if (d.PiePagina is { } pie) col.Item().Text(pie).FontSize(7).FontColor(Grigio);
            col.Item().AlignRight().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(7).FontColor(Grigio));
                t.Span("Pagina ");
                t.CurrentPageNumber();
                t.Span(" di ");
                t.TotalPages();
            });
        });
    })).GeneratePdf();

    private static void Intestazione(IContainer c, DocumentoPreventivo d) => c.Column(col =>
    {
        col.Item().Row(r =>
        {
            r.RelativeItem().Column(azienda =>
            {
                if (d.Azienda.Logo is { } logo) azienda.Item().Height(48).Width(160).Image(logo).FitArea();
                azienda.Item().Text(d.Azienda.Nome).FontSize(12).Bold();
                foreach (var riga in d.Azienda.Righe) azienda.Item().Text(riga).FontColor(Grigio);
            });
            r.ConstantItem(200).AlignRight().Column(doc =>
            {
                if (d.Commessa is { } commessa)
                {
                    doc.Item().AlignRight().Text($"Variante alla commessa {commessa}").FontSize(14).Bold();
                    doc.Item().AlignRight().Text($"Preventivo {d.Numero}");
                }
                else doc.Item().AlignRight().Text($"Preventivo {d.Numero}").FontSize(14).Bold();
                doc.Item().AlignRight().Text($"Data {Data(d.Data)}");
                doc.Item().AlignRight().Text($"Valido fino al {Data(d.ValidoFino)}");
            });
        });
        col.Item().PaddingTop(10).Row(r =>
        {
            r.RelativeItem().Column(v =>
            {
                if (d.Veicolo is not { } veicolo) return;
                v.Item().Text("Veicolo").FontColor(Grigio);
                v.Item().Text(veicolo);
            });
            r.ConstantItem(240).Column(cliente =>
            {
                cliente.Item().Text("Spettabile").FontColor(Grigio);
                cliente.Item().Text(d.Destinatario).Bold();
                foreach (var riga in d.RigheDestinatario) cliente.Item().Text(riga);
            });
        });
        col.Item().PaddingTop(8).LineHorizontal(0.5f).LineColor(Linea);
    });

    private static void Sezione(IContainer c, SezionePdf s, bool rapido) => c.Column(col =>
    {
        if (!rapido && s.Titolo is { } titolo)
            col.Item().PaddingBottom(2).Text(titolo).FontSize(10).Bold();
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(k =>
            {
                k.RelativeColumn();
                k.ConstantColumn(28);
                k.ConstantColumn(40);
                k.ConstantColumn(68);
                k.ConstantColumn(34);
                k.ConstantColumn(30);
                k.ConstantColumn(72);
            });
            t.Header(h =>
            {
                Titolo(h.Cell(), "Descrizione", false);
                Titolo(h.Cell(), "U.M.", false);
                Titolo(h.Cell(), "Q.tà", true);
                Titolo(h.Cell(), "Prezzo", true);
                Titolo(h.Cell(), "Sc. %", true);
                Titolo(h.Cell(), "IVA", true);
                Titolo(h.Cell(), "Importo", true);
            });
            foreach (var riga in s.Righe)
            {
                if (riga.Nota)
                {
                    Cella(t.Cell().ColumnSpan(7)).Text(riga.Descrizione).Italic().FontColor(Grigio);
                    continue;
                }
                Cella(t.Cell()).Column(testo =>
                {
                    testo.Item().Text(riga.Descrizione);
                    foreach (var comp in riga.Componenti)
                        testo.Item().PaddingLeft(8).Text($"• {Numero(comp.Quantita)} {comp.Unita} {comp.Descrizione}")
                            .FontSize(8).FontColor(Grigio);
                });
                Cella(t.Cell()).Text(riga.Unita ?? "");
                Cella(t.Cell()).AlignRight().Text(Numero(riga.Quantita));
                Cella(t.Cell()).AlignRight().Text(Euro(riga.PrezzoUnitario));
                Cella(t.Cell()).AlignRight().Text(riga.ScontoPercento == 0 ? "" : Numero(riga.ScontoPercento));
                Cella(t.Cell()).AlignRight().Text(Numero(riga.PercentualeIva) + "%");
                Cella(t.Cell()).AlignRight().Text(Euro(riga.Importo));
            }
        });
        if (!rapido)
            col.Item().PaddingTop(2).AlignRight().Text($"Totale {s.Titolo ?? "sezione"}: {Euro(s.Importo)}").Bold();
    });

    private static void Titolo(IContainer c, string testo, bool destra)
    {
        var cella = c.BorderBottom(0.8f).BorderColor(Grigio).PaddingVertical(2).PaddingHorizontal(2);
        (destra ? cella.AlignRight() : cella).Text(testo).FontSize(8).FontColor(Grigio);
    }

    private static IContainer Cella(IContainer c)
        => c.BorderBottom(0.5f).BorderColor(Linea).PaddingVertical(3).PaddingHorizontal(2);

    private static void Totali(IContainer c, DocumentoPreventivo d) => c.ShowEntire().Row(r =>
    {
        r.RelativeItem();
        r.ConstantItem(260).Column(col =>
        {
            void Voce(string nome, decimal valore, bool forte = false) => col.Item().Row(x =>
            {
                var stile = TextStyle.Default.FontSize(forte ? 12 : 9);
                if (forte) stile = stile.Bold();
                x.RelativeItem().Text(nome).Style(stile);
                x.ConstantItem(90).AlignRight().Text(Euro(valore)).Style(stile);
            });
            if (d.ScontoPercento > 0)
            {
                Voce("Totale righe", d.Lordo);
                Voce($"Sconto {Numero(d.ScontoPercento)}%", d.Imponibile - d.Lordo);
            }
            Voce("Imponibile", d.Imponibile);
            foreach (var iva in d.Riepilogo)
                Voce(iva.Natura is null
                    ? $"IVA {Numero(iva.Percentuale)}% su {Euro(iva.Imponibile)}"
                    : $"IVA {Numero(iva.Percentuale)}% ({iva.Natura}) su {Euro(iva.Imponibile)}", iva.Iva);
            col.Item().PaddingVertical(2).LineHorizontal(0.8f).LineColor(Grigio);
            Voce("Totale", d.Totale, forte: true);
            foreach (var riferimento in d.Riepilogo.Select(x => x.Riferimento).OfType<string>().Distinct())
                col.Item().PaddingTop(2).Text(riferimento).FontSize(7).FontColor(Grigio);
        });
    });

    private static void Paragrafo(ColumnDescriptor col, string titolo, string? testo)
    {
        if (string.IsNullOrWhiteSpace(testo)) return;
        col.Item().Column(c =>
        {
            c.Item().Text(titolo).FontColor(Grigio);
            c.Item().Text(testo);
        });
    }
}
