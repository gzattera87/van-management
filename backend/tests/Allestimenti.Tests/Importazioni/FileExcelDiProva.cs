using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using Allestimenti.Api.Funzionalita.Importazioni;

namespace Allestimenti.Tests.Importazioni;

/// <summary>File .xlsx costruiti in memoria e chiamate agli endpoint di importazione.</summary>
public static class FileExcelDiProva
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Una riga vuota (<c>[]</c>) lascia la riga del foglio vuota. Valori: string, double, int, decimal, XLError.</summary>
    public static byte[] Crea(string[] intestazioni, IEnumerable<object?[]> righe, string foglio = "Foglio1")
    {
        using var cartella = new XLWorkbook();
        var ws = cartella.Worksheets.Add(foglio);
        for (var c = 0; c < intestazioni.Length; c++) ws.Cell(1, c + 1).Value = intestazioni[c];
        var r = 2;
        foreach (var riga in righe)
        {
            for (var c = 0; c < riga.Length; c++)
            {
                var cella = ws.Cell(r, c + 1);
                switch (riga[c])
                {
                    case null: break;
                    case double n: cella.Value = n; break;
                    case int i: cella.Value = i; break;
                    case decimal m: cella.Value = m; break;
                    case XLError e: cella.Value = e; break;
                    default: cella.Value = riga[c]!.ToString(); break;
                }
            }
            r++;
        }
        using var flusso = new MemoryStream();
        cartella.SaveAs(flusso);
        return flusso.ToArray();
    }

    public static string Url(int azienda, string anagrafica, string azione)
        => $"/api/v1/aziende/{azienda}/gestione/importazioni/{anagrafica}/{azione}";

    public static Task<HttpResponseMessage> AnteprimaAsync(this HttpClient c, int azienda, string anagrafica, byte[] file,
        string nomeFile = "file.xlsx")
    {
        var form = new MultipartFormDataContent();
        var contenuto = new ByteArrayContent(file);
        contenuto.Headers.ContentType = new MediaTypeHeaderValue(ModelloExcel.ContentType);
        form.Add(contenuto, "file", nomeFile);
        return c.PostAsync(Url(azienda, anagrafica, "anteprima"), form);
    }

    public static async Task<AnteprimaDto<T>> LeggiAnteprimaAsync<T>(this HttpClient c, int azienda, string anagrafica, byte[] file)
    {
        var r = await c.AnteprimaAsync(azienda, anagrafica, file);
        Assert.Equal(System.Net.HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<AnteprimaDto<T>>(Json))!;
    }

    public static Task<HttpResponseMessage> ConfermaAsync<T>(this HttpClient c, int azienda, string anagrafica, IEnumerable<T> elementi)
        => c.PostAsJsonAsync(Url(azienda, anagrafica, "conferma"), new { elementi = elementi.ToList() }, Json);

    /// <summary>I dati degli elementi validi dell'anteprima, come li invia l'app.</summary>
    public static List<T> Validi<T>(this AnteprimaDto<T> a)
        => [.. a.Elementi.Where(e => e.Stato == StatoElemento.Valido).Select(e => e.Dati!)];
}

/// <summary>Modello con colonne a piacere, per provare lettore e generatore indipendentemente dalle anagrafiche.</summary>
public sealed class ModelloDiProva(string foglio, params ColonnaModello[] colonne) : IModello
{
    public string Nome => "prova";
    public string Foglio => foglio;
    public IReadOnlyList<ColonnaModello> Colonne => colonne;
    public IReadOnlyList<string> Istruzioni { get; } = [];
}
