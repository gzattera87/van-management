using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

/// <summary>Parte comune a tutte le anagrafiche: lettura, stati degli elementi e conferma tutto-o-niente.</summary>
public static class MotoreImportazione
{
    public const string MotivoGiaPresente = "Già presente nell'azienda";

    /// <summary>Legge il file caricato (solo in memoria, mai su disco) e lo trasforma in elementi del tracciato.</summary>
    public static async Task<List<ElementoLetto<T>>> LeggiAsync<T>(ITracciato<T> t, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new FileNonValidoException("Seleziona un file .xlsx.");
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new FileNonValidoException("Il file deve essere in formato .xlsx.");
        if (file.Length > LettoreExcel.DimensioneMassima) throw new FileNonValidoException("Il file supera 5 MB.");

        using var memoria = new MemoryStream((int)file.Length);
        await file.CopyToAsync(memoria, ct);
        memoria.Position = 0;
        return t.Costruisci(LettoreExcel.Leggi(memoria, t));
    }

    /// <summary>
    /// Errore se ci sono errori di lettura o delle regole, o se una chiave ripete quella di un elemento precedente del
    /// file; altrimenti Già presente se una chiave coincide con un esistente; altrimenti Valido.
    /// </summary>
    public static AnteprimaDto<T> Stati<T>(ITracciato<T> t, IReadOnlyList<ElementoLetto<T>> elementi, HashSet<string> esistenti)
    {
        t.Contesto([.. elementi.Select(e => e.Dati)]);
        var viste = new Dictionary<string, int>();
        var risultato = new List<ElementoAnteprima<T>>();
        foreach (var e in elementi)
        {
            var righe = t.Righe(e.Dati);
            var prima = righe.FirstOrDefault();
            var errori = new List<Motivo>(e.Errori);
            // Una cella illeggibile non va segnalata due volte (lettura e validatore).
            var illeggibili = e.Errori.Where(m => m.Colonna is not null).Select(m => (m.Riga, m.Colonna)).ToHashSet();
            errori.AddRange(t.Valida(e.Dati).Where(m => m.Colonna is null || !illeggibili.Contains((m.Riga, m.Colonna))));

            var chiavi = t.Chiavi(e.Dati).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
            if (chiavi.Select(k => viste.TryGetValue(k, out var r) ? r : (int?)null).FirstOrDefault(r => r is not null) is { } ripetuta)
                errori.Add(new Motivo(prima, null, $"Ripetuto alla riga {ripetuta}"));
            foreach (var k in chiavi) viste.TryAdd(k, prima);

            var stato = errori.Count > 0 ? StatoElemento.Errore
                : chiavi.Any(esistenti.Contains) ? StatoElemento.GiaPresente
                : StatoElemento.Valido;
            risultato.Add(new ElementoAnteprima<T>(righe, stato,
                [.. errori.OrderBy(m => m.Riga).Select(m => m.ToString()).Distinct()],
                t.Descrizione(e.Dati), stato == StatoElemento.Errore ? default : e.Dati,
                stato == StatoElemento.Valido ? t.Avviso(e.Dati) : null));
        }
        return new AnteprimaDto<T>(risultato,
            risultato.Count(x => x.Stato == StatoElemento.Valido),
            risultato.Count(x => x.Stato == StatoElemento.Errore),
            risultato.Count(x => x.Stato == StatoElemento.GiaPresente));
    }

    /// <summary>
    /// Rivalida gli elementi ricevuti (il client non è fidato) anche rispetto agli esistenti di adesso: con un errore
    /// risponde 400 con chiavi "riga N" e non registra nulla; altrimenti li registra in un'unica transazione.
    /// </summary>
    public static async Task<IResult> ConfermaAsync<T>(ITracciato<T> t, List<T> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var esistenti = await t.ChiaviEsistentiAsync(c.Db, ct);
        var stati = Stati(t, elementi.Select(e => new ElementoLetto<T>(e, [])).ToList(), esistenti);

        var errori = new Dictionary<string, string[]>();
        for (var i = 0; i < stati.Elementi.Count; i++)
        {
            var s = stati.Elementi[i];
            var motivi = s.Stato switch
            {
                StatoElemento.Errore => s.Errori,
                StatoElemento.GiaPresente => [t.MotivoGiaPresente],
                _ => null,
            };
            if (motivi is null) continue;
            var chiave = $"riga {(s.Righe.Length > 0 ? s.Righe[0] : i + 1)}";
            errori[chiave] = [.. errori.GetValueOrDefault(chiave, []), .. motivi];
        }
        if (errori.Count > 0) return Results.ValidationProblem(errori, title: "Alcuni elementi non sono più validi");

        await using (var tx = await c.Db.Database.BeginTransactionAsync(ct))
        {
            try
            {
                await t.CreaAsync(elementi, c, ct);
                await c.Db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Scrittura concorrente: la transazione si annulla alla dispose, nulla resta salvato.
                return Esiti.Campo("elementi", t.ErroreUnicita);
            }
            catch (NumeratoreEsauritoException e)
            {
                return Esiti.Conflitto(e.Message);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Esiti.Campo("elementi", t.ErroreUnicita);
            }
            await tx.CommitAsync(ct);
        }
        t.DopoConferma(c);
        return Results.Ok(new EsitoImportazioneDto(elementi.Count));
    }
}

/// <summary>Esegue i validatori dell'app e ne riporta gli errori alle righe e alle colonne del modello.</summary>
public static class Regole
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    public static List<Motivo> Valida<TReq>(IValidator<TReq> validator, TReq req, int riga, IReadOnlyList<ColonnaModello> colonne)
    {
        // Messaggi predefiniti di FluentValidation in italiano, solo per questa validazione.
        var precedente = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = It;
        try
        {
            return validator.Validate(req).Errors.Select(f =>
            {
                var col = colonne.FirstOrDefault(c => c.Chiave == f.PropertyName);
                return new Motivo(riga, col?.Chiave, Testo(f, col));
            }).ToList();
        }
        finally
        {
            CultureInfo.CurrentUICulture = precedente;
        }
    }

    /// <summary>Il nome della proprietà diventa l'intestazione della colonna; senza nominarla, la si antepone.</summary>
    private static string Testo(FluentValidation.Results.ValidationFailure f, ColonnaModello? col)
    {
        if (col is null) return f.ErrorMessage;
        var nome = f.FormattedMessagePlaceholderValues?.GetValueOrDefault("PropertyName") as string;
        if (nome is not null && f.ErrorMessage.Contains($"'{nome}'"))
            return f.ErrorMessage.Replace($"'{nome}'", $"'{col.Intestazione}'");
        return LettoreExcel.Normalizza(f.ErrorMessage).Contains(LettoreExcel.Normalizza(col.Intestazione))
            ? f.ErrorMessage
            : $"{col.Intestazione}: {f.ErrorMessage}";
    }
}
