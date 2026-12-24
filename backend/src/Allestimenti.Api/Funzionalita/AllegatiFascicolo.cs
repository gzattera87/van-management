using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Formati ammessi per un allegato, riconosciuti dal contenuto, e nomi di file sicuri.</summary>
public static class FileAllegati
{
    public const int DimensioneMassima = 10 * 1024 * 1024;
    private const int LunghezzaNome = 150;

    /// <summary>Null se il contenuto non è PDF, JPEG, PNG o WebP.</summary>
    public static (string Tipo, string Estensione)? Riconosci(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith("%PDF-"u8)) return ("application/pdf", "pdf");
        if (b.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ("image/png", "png");
        return ImmaginiFoto.Riconosci(b) switch
        {
            ImmaginiFoto.Formato.Jpeg => ("image/jpeg", "jpg"),
            ImmaginiFoto.Formato.Webp => ("image/webp", "webp"),
            _ => null,
        };
    }

    /// <summary>Senza percorsi né caratteri che un file system rifiuta.</summary>
    public static string Pulisci(string? nome, int massimo = LunghezzaNome)
    {
        var testo = new StringBuilder();
        foreach (var c in nome ?? "")
            testo.Append(char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? '-' : c);
        var pulito = testo.ToString().Trim(' ', '.', '-');
        if (pulito.Length > massimo) pulito = pulito[..massimo].TrimEnd(' ', '.');
        return pulito.Length == 0 ? "documento" : pulito;
    }

    /// <summary>Il nome scelto dall'utente, con l'estensione che corrisponde al contenuto.</summary>
    public static string Nome(string? originale, string estensione)
    {
        var nome = Pulisci(originale, 200);
        var attuale = Path.GetExtension(nome).TrimStart('.').ToLowerInvariant();
        if (attuale == estensione || estensione == "jpg" && attuale == "jpeg") nome = nome[..^(attuale.Length + 1)];
        return $"{Pulisci(nome, LunghezzaNome - estensione.Length - 1)}.{estensione}";
    }
}

/// <summary>Allegati delle voci, collegamento alle foto e archivio zip.</summary>
public static partial class FascicoliEndpoints
{
    private static async Task<IResult> AllegaAsync(int id, int voceId, IFormFile? file, [FromForm] int? fotoId,
        AllestimentiDbContext db, ContestoRichiesta ctx, IAziendaCorrente azienda, IArchivioFile archivio,
        ILogger<AllegatoFascicolo> log, CancellationToken ct)
    {
        var (commessa, voce, errore) = await VoceAsync(db, id, voceId, ct);
        if (errore is not null) return errore;
        if (file is null == fotoId is null) return Esiti.Campo("file", "Scegli un file oppure una foto");

        var allegato = new AllegatoFascicolo { VoceId = voce!.Id, CreatoDaId = ctx.DipendenteId };
        if (fotoId is { } fid)
        {
            if (await db.FotoCommesse.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fid && f.CommessaId == commessa!.Id, ct)
                is not { } foto)
                return Esiti.Campo("fotoId", "Foto non valida");
            if (await db.AllegatiFascicolo.AnyAsync(a => a.VoceId == voceId && a.FotoId == fid, ct))
                return Esiti.Conflitto("La foto è già collegata a questa voce");
            var webp = foto.ChiaveFile.EndsWith(".webp", StringComparison.Ordinal);
            allegato.FotoId = fid;
            allegato.ChiaveFile = foto.ChiaveFile;
            allegato.TipoContenuto = webp ? "image/webp" : "image/jpeg";
            allegato.NomeFile = FileAllegati.Nome(foto.Didascalia ?? $"foto {foto.Id}", webp ? "webp" : "jpg");
            // La foto occupa anche la miniatura: è la misura già nota, senza rileggere il file.
            allegato.Byte = foto.Byte;
            db.AllegatiFascicolo.Add(allegato);
            if (await db.SalvaOConflittoAsync("La foto è già collegata a questa voce", ct) is { } doppia) return doppia;
        }
        else
        {
            if (file!.Length == 0) return Esiti.Campo("file", "Il file è vuoto");
            if (file.Length > FileAllegati.DimensioneMassima) return Esiti.Campo("file", "Il file supera 10 MB");
            using var memoria = new MemoryStream((int)file.Length);
            await using (var sorgente = file.OpenReadStream()) await sorgente.CopyToAsync(memoria, ct);
            if (FileAllegati.Riconosci(memoria.GetBuffer().AsSpan(0, (int)memoria.Length)) is not var (tipo, estensione))
                return Esiti.Campo("file", "Sono ammessi solo PDF, JPEG, PNG e WebP");

            allegato.NomeFile = FileAllegati.Nome(file.FileName, estensione);
            allegato.TipoContenuto = tipo;
            allegato.Byte = (int)memoria.Length;
            allegato.ChiaveFile = $"fascicoli/{azienda.Id}/{commessa!.Id}/{Guid.NewGuid():N}.{estensione}";
            // Il file si scrive prima del commit: se il salvataggio fallisce resta orfano, mai una riga senza file.
            memoria.Position = 0;
            await archivio.SalvaAsync(allegato.ChiaveFile, memoria, tipo, ct);
            db.AllegatiFascicolo.Add(allegato);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                await CommesseEndpoints.ProvaEliminaAsync(archivio, allegato.ChiaveFile, log, CancellationToken.None);
                throw;
            }
        }
        return Results.Created((string?)null, await SchedaAsync(db, archivio, id, ct));
    }

    private static Task<AllegatoFascicolo?> AllegatoAsync(AllestimentiDbContext db, int commessaId, int voceId,
        int allegatoId, CancellationToken ct)
        // Il filtro per azienda è sul fascicolo: allegati e voci sono figli.
        => db.Fascicoli.Where(f => f.CommessaId == commessaId).SelectMany(f => f.Voci).Where(v => v.Id == voceId)
            .SelectMany(v => v.Allegati).FirstOrDefaultAsync(a => a.Id == allegatoId, ct);

    private static async Task<IResult> EliminaAllegatoAsync(int id, int voceId, int allegatoId, AllestimentiDbContext db,
        IArchivioFile archivio, ILogger<AllegatoFascicolo> log, CancellationToken ct)
    {
        var (_, _, errore) = await VoceAsync(db, id, voceId, ct);
        if (errore is not null) return errore;
        if (await AllegatoAsync(db, id, voceId, allegatoId, ct) is not { } a) return Results.NotFound();
        db.AllegatiFascicolo.Remove(a);
        await db.SaveChangesAsync(ct);
        // Il file di un collegamento è quello della foto: resta.
        if (a.FotoId is null) await CommesseEndpoints.ProvaEliminaAsync(archivio, a.ChiaveFile, log, ct);
        return Results.Ok(await SchedaAsync(db, archivio, id, ct));
    }

    private static async Task<IResult> FileAsync(int id, int voceId, int allegatoId, AllestimentiDbContext db,
        IArchivioFile archivio, CancellationToken ct)
    {
        if (await AllegatoAsync(db, id, voceId, allegatoId, ct) is not { } a) return Results.NotFound();
        return await archivio.LeggiAsync(a.ChiaveFile, ct) is { } contenuto
            ? Results.File(contenuto, a.TipoContenuto, a.NomeFile)
            : Results.NotFound();
    }

    /// <summary>Una cartella per voce, numerata. Si scrive mentre si legge, senza tenere l'archivio in memoria.</summary>
    private static async Task<IResult> ZipAsync(int id, AllestimentiDbContext db, IArchivioFile archivio,
        HttpContext http, CancellationToken ct)
    {
        if (await db.Commesse.Where(c => c.Id == id).Select(c => new { c.Anno, c.Numero }).FirstOrDefaultAsync(ct)
            is not { } commessa)
            return Results.NotFound();
        if (await db.Fascicoli.AsNoTracking().Include(f => f.Voci).ThenInclude(v => v.Allegati).AsSplitQuery()
                .FirstOrDefaultAsync(f => f.CommessaId == id, ct) is not { } fascicolo)
            return Results.NotFound();

        var file = new List<(string Percorso, string Chiave)>();
        var numero = 0;
        foreach (var voce in fascicolo.Voci.OrderBy(v => v.Ordine).ThenBy(v => v.Id))
        {
            numero++;
            var cartella = $"{numero:00} - {FileAllegati.Pulisci(voce.Titolo, 80)}";
            var usati = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in voce.Allegati.OrderBy(a => a.Id))
            {
                var nome = a.NomeFile;
                for (var n = 2; !usati.Add(nome); n++)
                    nome = $"{Path.GetFileNameWithoutExtension(a.NomeFile)} ({n}){Path.GetExtension(a.NomeFile)}";
                file.Add(($"{cartella}/{nome}", a.ChiaveFile));
            }
        }

        // ZipArchive scrive intestazioni e indice in modo sincrono anche con le sue API asincrone.
        if (http.Features.Get<IHttpBodyControlFeature>() is { } corpo) corpo.AllowSynchronousIO = true;
        return Results.Stream(async uscita =>
        {
            await using var zip = await ZipArchive.CreateAsync(uscita, ZipArchiveMode.Create, leaveOpen: true, null, ct);
            var mancanti = new List<string>();
            foreach (var (percorso, chiave) in file)
            {
                await using var sorgente = await archivio.LeggiAsync(chiave, ct);
                if (sorgente is null)
                {
                    mancanti.Add(percorso);
                    continue;
                }
                // PDF e immagini sono già compressi.
                await using var voce = await zip.CreateEntry(percorso, CompressionLevel.NoCompression).OpenAsync(ct);
                await sorgente.CopyToAsync(voce, ct);
            }
            if (mancanti.Count > 0)
            {
                await using var avviso = await zip.CreateEntry("FILE MANCANTI.txt").OpenAsync(ct);
                await avviso.WriteAsync(Encoding.UTF8.GetBytes(string.Join("\r\n", mancanti)), ct);
            }
        }, "application/zip", $"Fascicolo {commessa.Numero}-{commessa.Anno}.zip");
    }
}
