using System.IO.Compression;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public static partial class FattureEndpoints
{
    /// <summary>
    /// Zip del mese per il commercialista: XML, PDF e registro Excel con imponibile e IVA per aliquota. Comprende le
    /// fatture emesse e caricate; le note di credito hanno gli importi negativi.
    /// </summary>
    private static async Task<IResult> EsportaAsync([FromQuery] short? anno, [FromQuery] short? mese, AllestimentiDbContext db,
        IArchivioFile archivio, ILogger<Fattura> log, CancellationToken ct)
    {
        if (anno is null or < 2000 or > 2200) return Esiti.Campo("anno", "Indica l'anno");
        if (mese is null or < 1 or > 12) return Esiti.Campo("mese", "Indica il mese, da 1 a 12");
        var dal = new DateOnly(anno.Value, mese.Value, 1);
        var al = dal.AddMonths(1);
        var fatture = await db.Fatture.AsNoTracking().Include(f => f.Righe).AsSplitQuery()
            .Where(f => f.Data >= dal && f.Data < al && (f.Stato == StatoFattura.Emessa || f.Stato == StatoFattura.Caricata))
            .OrderBy(f => f.Numero).ToListAsync(ct);
        var clienti = await db.Soggetti.AsNoTracking().Where(s => fatture.Select(f => f.SoggettoId).Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);

        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, true))
        {
            foreach (var f in fatture)
            {
                await AggiungiAsync(zip, "xml/" + f.NomeFile, f.ChiaveXml, archivio, log, ct);
                await AggiungiAsync(zip, $"pdf/{(f.NumeroStampato ?? f.Id.ToString()).Replace('/', '-')}.pdf", f.ChiavePdf, archivio, log, ct);
            }
            var registro = zip.CreateEntry($"registro-{anno}-{mese:00}.xlsx");
            await using var uscita = registro.Open();
            using var libro = Registro(fatture, clienti);
            libro.SaveAs(uscita);
        }
        return Results.File(memoria.ToArray(), "application/zip", $"fatture-{anno}-{mese:00}.zip");
    }

    private static async Task AggiungiAsync(ZipArchive zip, string nome, string? chiave, IArchivioFile archivio, ILogger log, CancellationToken ct)
    {
        if (chiave is null) return;
        try
        {
            await using var origine = await archivio.LeggiAsync(chiave, ct);
            if (origine is null) return;
            await using var destinazione = zip.CreateEntry(nome).Open();
            await origine.CopyToAsync(destinazione, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "File {Chiave} non letto per l'esportazione", chiave);
        }
    }

    private static XLWorkbook Registro(IReadOnlyList<Fattura> fatture, IReadOnlyDictionary<int, Soggetto> clienti)
    {
        var libro = new XLWorkbook();
        var foglio = libro.AddWorksheet("Registro");
        string[] titoli = ["Numero", "Data", "Tipo", "Cliente", "P. IVA", "Codice fiscale", "Aliquota %", "Natura", "Imponibile", "IVA", "Totale documento"];
        for (var c = 0; c < titoli.Length; c++) foglio.Cell(1, c + 1).Value = titoli[c];
        foglio.Row(1).Style.Font.Bold = true;

        var riga = 2;
        var riepilogo = new Dictionary<(decimal, string?), (decimal Imponibile, decimal Iva)>();
        foreach (var f in fatture)
        {
            var segno = f.Tipo == TipoFattura.NotaCredito ? -1 : 1;
            var dati = f.DatiCliente is { } json
                ? System.Text.Json.JsonSerializer.Deserialize<Domain.FatturaPa.CessionarioFatturaPa>(json, Json)
                : null;
            var cliente = dati is not null ? (dati.Forma == FormaSoggetto.Privato ? $"{dati.Cognome} {dati.Nome}" : dati.Denominazione)
                : clienti.GetValueOrDefault(f.SoggettoId)?.NomeCompleto;
            foreach (var q in CalcolatoreFattura.Totali(f.Righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva)
                .Select(r => new RigaDaTotalizzare(r.PercentualeIva, r.NaturaIva, r.Importo))).PerAliquota)
            {
                foglio.Cell(riga, 1).Value = f.NumeroStampato;
                foglio.Cell(riga, 2).Value = f.Data.ToDateTime(TimeOnly.MinValue);
                foglio.Cell(riga, 3).Value = f.Tipo switch { TipoFattura.Acconto => "Acconto", TipoFattura.NotaCredito => "Nota di credito", _ => "Fattura" };
                foglio.Cell(riga, 4).Value = cliente;
                foglio.Cell(riga, 5).Value = dati?.PartitaIva;
                foglio.Cell(riga, 6).Value = dati?.CodiceFiscale;
                foglio.Cell(riga, 7).Value = q.Percentuale;
                foglio.Cell(riga, 8).Value = q.Natura;
                foglio.Cell(riga, 9).Value = segno * q.Imponibile;
                foglio.Cell(riga, 10).Value = segno * q.Iva;
                foglio.Cell(riga, 11).Value = segno * f.Totale;
                riepilogo[(q.Percentuale, q.Natura)] = riepilogo.GetValueOrDefault((q.Percentuale, q.Natura))
                    is var p ? (p.Imponibile + segno * q.Imponibile, p.Iva + segno * q.Iva) : default;
                riga++;
            }
        }
        foglio.Column(2).Style.DateFormat.Format = "dd/MM/yyyy";
        foreach (var c in new[] { 9, 10, 11 }) foglio.Column(c).Style.NumberFormat.Format = "#,##0.00";
        foglio.Columns().AdjustToContents();

        var sintesi = libro.AddWorksheet("Per aliquota");
        string[] intestazioni = ["Aliquota %", "Natura", "Imponibile", "IVA"];
        for (var c = 0; c < intestazioni.Length; c++) sintesi.Cell(1, c + 1).Value = intestazioni[c];
        sintesi.Row(1).Style.Font.Bold = true;
        var r2 = 2;
        foreach (var (k, v) in riepilogo.OrderByDescending(x => x.Key.Item1).ThenBy(x => x.Key.Item2))
        {
            sintesi.Cell(r2, 1).Value = k.Item1;
            sintesi.Cell(r2, 2).Value = k.Item2;
            sintesi.Cell(r2, 3).Value = v.Imponibile;
            sintesi.Cell(r2, 4).Value = v.Iva;
            r2++;
        }
        sintesi.Cell(r2, 1).Value = "Totale";
        sintesi.Cell(r2, 3).Value = riepilogo.Values.Sum(v => v.Imponibile);
        sintesi.Cell(r2, 4).Value = riepilogo.Values.Sum(v => v.Iva);
        sintesi.Row(r2).Style.Font.Bold = true;
        foreach (var c in new[] { 3, 4 }) sintesi.Column(c).Style.NumberFormat.Format = "#,##0.00";
        sintesi.Columns().AdjustToContents();
        return libro;
    }
}
