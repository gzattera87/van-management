using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Formato di un'immagine riconosciuto dal contenuto e rimozione dei metadati (EXIF, posizione).</summary>
public static class ImmaginiFoto
{
    public const int DimensioneMassima = 2 * 1024 * 1024;

    public enum Formato { Sconosciuto, Jpeg, Webp }

    public static Formato Riconosci(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 4 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return Formato.Jpeg;
        if (b.Length >= 16 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WEBP"u8)) return Formato.Webp;
        return Formato.Sconosciuto;
    }

    public static string Estensione(Formato f) => f == Formato.Webp ? "webp" : "jpg";

    public static string Tipo(Formato f) => f == Formato.Webp ? "image/webp" : "image/jpeg";

    /// <summary>Toglie i segmenti APP1 (EXIF, XMP) di un JPEG o i blocchi EXIF e XMP di un WebP. Null se il file è guasto.</summary>
    public static byte[]? SenzaMetadati(byte[] dati, Formato f) => f == Formato.Jpeg ? PulisciJpeg(dati) : PulisciWebp(dati);

    private static byte[]? PulisciJpeg(byte[] d)
    {
        using var uscita = new MemoryStream(d.Length);
        uscita.Write(d, 0, 2); // SOI
        var i = 2;
        while (i + 4 <= d.Length)
        {
            if (d[i] != 0xFF) return null;
            var marcatore = d[i + 1];
            if (marcatore == 0xFF) { i++; continue; }
            // Dopo l'inizio della scansione restano i dati compressi: si copiano così come sono.
            if (marcatore == 0xDA)
            {
                uscita.Write(d, i, d.Length - i);
                return uscita.ToArray();
            }
            if (marcatore is 0x01 or >= 0xD0 and <= 0xD8)
            {
                uscita.Write(d, i, 2);
                i += 2;
                continue;
            }
            var lunghezza = d[i + 2] << 8 | d[i + 3];
            if (lunghezza < 2 || i + 2 + lunghezza > d.Length) return null;
            // APP1 (EXIF, XMP) e APP13 (IPTC) si scartano; il resto resta.
            if (marcatore is not (0xE1 or 0xED)) uscita.Write(d, i, 2 + lunghezza);
            i += 2 + lunghezza;
        }
        return null;
    }

    private static byte[]? PulisciWebp(byte[] d)
    {
        var chunk = new List<(string Id, int Inizio, int Dati)>();
        var i = 12;
        while (i + 8 <= d.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(d, i, 4);
            var n = BitConverter.ToInt32(d, i + 4);
            if (n < 0 || (long)i + 8 + n > d.Length) return null;
            chunk.Add((id, i, n));
            i += 8 + n + (n & 1);
        }
        using var uscita = new MemoryStream(d.Length);
        uscita.Write(d, 0, 12);
        foreach (var (id, inizio, n) in chunk)
        {
            if (id is "EXIF" or "XMP ") continue;
            var tutto = 8 + n + (n & 1);
            var copia = new byte[Math.Min(tutto, d.Length - inizio)];
            Array.Copy(d, inizio, copia, 0, copia.Length);
            // VP8X: i bit 0x08 (EXIF) e 0x04 (XMP) dicono che i blocchi ci sono.
            if (id == "VP8X" && copia.Length > 8) copia[8] &= 0xF3;
            uscita.Write(copia, 0, copia.Length);
        }
        var risultato = uscita.ToArray();
        BitConverter.GetBytes(risultato.Length - 8).CopyTo(risultato, 4);
        return risultato;
    }
}

/// <summary>Foto delle commesse: raccolta, consultazione, eliminazione e spazio occupato.</summary>
public static class FotoCommesseEndpoints
{
    public const long SogliaSpazio = 7L * 1024 * 1024 * 1024;
    private static readonly TimeSpan FinestraEliminazione = TimeSpan.FromHours(24);

    public static void MapFotoCommessa(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/foto", ElencoAsync);
        g.MapPost("/{id:int}/foto", CaricaAsync).DisableAntiforgery();
        g.MapGet("/{id:int}/foto/{fotoId:int}/file", FileAsync);
        g.MapDelete("/{id:int}/foto/{fotoId:int}", EliminaAsync);
    }

    /// <summary>/admin/impostazioni/spazio-foto.</summary>
    public static void MapSpazioFoto(this RouteGroupBuilder g) => g.MapGet("/spazio-foto", SpazioAsync);

    private static bool Gestione(ContestoRichiesta ctx) => ctx.Ruolo != RuoloDipendente.Operatore;

    /// <summary>L'Operatore vede le commesse non consegnate né annullate; l'ufficio anche quelle consegnate.</summary>
    private static Task<Commessa?> TrovaAsync(AllestimentiDbContext db, ContestoRichiesta ctx, int id, CancellationToken ct)
        => db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id
            && (c.Stato != StatoCommessa.Consegnata && c.Stato != StatoCommessa.Annullata || ctx.Ruolo != RuoloDipendente.Operatore),
            ct);

    private static async Task<IResult> ElencoAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IArchivioFile archivio, TimeProvider clock, CancellationToken ct)
    {
        if (await TrovaAsync(db, ctx, id, ct) is null) return Results.NotFound();
        var foto = await db.FotoCommesse.AsNoTracking().Where(f => f.CommessaId == id)
            .OrderBy(f => f.ScattataIl).ThenBy(f => f.Id).ToListAsync(ct);
        var fasi = await db.FasiCommessa.AsNoTracking().Where(f => f.CommessaId == id)
            .ToDictionaryAsync(f => f.Id, f => f.Descrizione, ct);
        var nomi = await CommesseEndpoints.NomiDipendentiAsync(db, foto.Select(f => f.CreatoDaId), ct);
        var ora = clock.GetUtcNow();

        // Le firme degli indirizzi si chiedono in parallelo: con un archivio remoto sono 2 chiamate per foto.
        var risultato = await Task.WhenAll(foto.Select(async f => new FotoDto(f.Id, f.FaseId,
            f.FaseId is { } fid ? fasi.GetValueOrDefault(fid) : null, f.Momento,
            f.Didascalia, f.ScattataIl, f.CreatoDaId, f.CreatoDaId is { } d ? nomi.GetValueOrDefault(d) : null,
            await UrlAsync(archivio, id, f.Id, f.ChiaveFile, false, ct),
            await UrlAsync(archivio, id, f.Id, f.ChiaveMiniatura, true, ct), Eliminabile(f, ctx, ora))));
        return Results.Ok(risultato);
    }

    private static bool Eliminabile(FotoCommessa f, ContestoRichiesta ctx, DateTimeOffset ora)
        => Gestione(ctx) || f.CreatoDaId == ctx.DipendenteId && ora - f.CreatoIl <= FinestraEliminazione;

    /// <summary>URL firmato da 5 minuti; con l'archivio locale (sviluppo e test) la rotta che serve il file.</summary>
    private static async Task<string> UrlAsync(IArchivioFile archivio, int commessaId, int fotoId, string chiave,
        bool miniatura, CancellationToken ct)
    {
        var url = await archivio.UrlFirmatoAsync(chiave, PreventiviEndpoints.DurataUrl, ct);
        return url.IsFile ? $"commesse/{commessaId}/foto/{fotoId}/file" + (miniatura ? "?miniatura=true" : "") : url.AbsoluteUri;
    }

    private static async Task<IResult> FileAsync(int id, int fotoId, [FromQuery] bool? miniatura, AllestimentiDbContext db,
        ContestoRichiesta ctx, IArchivioFile archivio, CancellationToken ct)
    {
        if (await TrovaAsync(db, ctx, id, ct) is null) return Results.NotFound();
        if (await db.FotoCommesse.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fotoId && f.CommessaId == id, ct) is not { } f)
            return Results.NotFound();
        var chiave = miniatura == true ? f.ChiaveMiniatura : f.ChiaveFile;
        return await archivio.LeggiAsync(chiave, ct) is { } file
            ? Results.File(file, chiave.EndsWith(".webp", StringComparison.Ordinal) ? "image/webp" : "image/jpeg")
            : Results.NotFound();
    }

    /// <summary>Multipart: <c>file</c> (1600 px), <c>miniatura</c> (320 px, facoltativa), <c>momento</c>, <c>faseId</c>, <c>didascalia</c>.</summary>
    private static async Task<IResult> CaricaAsync(int id, IFormFile? file, IFormFile? miniatura,
        [FromForm] string? momento, [FromForm] int? faseId, [FromForm] string? didascalia, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, IArchivioFile archivio, TimeProvider clock, ILogger<FotoCommessa> log,
        CancellationToken ct)
    {
        if (await TrovaAsync(db, ctx, id, ct) is not { } commessa) return Results.NotFound();
        if (commessa.Stato == StatoCommessa.Annullata) return Esiti.Conflitto("La commessa è annullata");
        if (!Enum.TryParse<MomentoFoto>(momento, out var m) || !Enum.IsDefined(m))
            return Esiti.Campo("momento", "Indica il momento: Arrivo, Lavorazione, Consegna o Danno");
        if (didascalia is { Length: > 200 }) return Esiti.Campo("didascalia", "Al massimo 200 caratteri");
        if (faseId is { } fid && !await db.FasiCommessa.AnyAsync(f => f.Id == fid && f.CommessaId == id, ct))
            return Esiti.Campo("faseId", "Fase non valida");

        var principale = await LeggiImmagineAsync(file, "file", ct);
        if (principale.Errore is not null) return principale.Errore;
        var piccola = miniatura is null ? default : await LeggiImmagineAsync(miniatura, "miniatura", ct);
        if (piccola.Errore is not null) return piccola.Errore;

        var nome = Guid.NewGuid().ToString("N");
        var cartella = $"foto/{azienda.Id}/{id}/";
        var chiaveFile = $"{cartella}{nome}.{ImmaginiFoto.Estensione(principale.Formato)}";
        var chiaveMiniatura = piccola.Dati is null
            ? chiaveFile
            : $"{cartella}{nome}-m.{ImmaginiFoto.Estensione(piccola.Formato)}";
        var byteTotali = principale.Dati!.Length + (piccola.Dati?.Length ?? 0);

        // I file si scrivono prima del commit: se il salvataggio fallisce restano file orfani, mai righe senza file.
        await archivio.SalvaAsync(chiaveFile, new MemoryStream(principale.Dati), ImmaginiFoto.Tipo(principale.Formato), ct);
        if (piccola.Dati is not null)
            await archivio.SalvaAsync(chiaveMiniatura, new MemoryStream(piccola.Dati), ImmaginiFoto.Tipo(piccola.Formato), ct);

        var foto = new FotoCommessa
        {
            CommessaId = id, FaseId = faseId, Momento = m, Didascalia = CommesseEndpoints.Pulito(didascalia),
            ChiaveFile = chiaveFile, ChiaveMiniatura = chiaveMiniatura, Byte = byteTotali, ScattataIl = clock.GetUtcNow(),
        };
        foto.Firma(ctx, true);
        db.FotoCommesse.Add(foto);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            // Il salvataggio è fallito: i file appena scritti non hanno una riga e si tolgono subito.
            await CommesseEndpoints.ProvaEliminaAsync(archivio, chiaveFile, log, CancellationToken.None);
            if (chiaveMiniatura != chiaveFile) await CommesseEndpoints.ProvaEliminaAsync(archivio, chiaveMiniatura, log, CancellationToken.None);
            throw;
        }
        return Results.Created((string?)null, new
        {
            foto.Id, foto.CommessaId, foto.FaseId, foto.Momento, foto.Didascalia, foto.ScattataIl,
        });
    }

    private static async Task<(byte[]? Dati, ImmaginiFoto.Formato Formato, IResult? Errore)> LeggiImmagineAsync(
        IFormFile? file, string campo, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return (null, default, Esiti.Campo(campo, "Manca la foto"));
        if (file.Length > ImmaginiFoto.DimensioneMassima)
            return (null, default, Esiti.Campo(campo, "La foto supera 2 MB"));
        using var memoria = new MemoryStream((int)file.Length);
        await using (var sorgente = file.OpenReadStream()) await sorgente.CopyToAsync(memoria, ct);
        var dati = memoria.ToArray();
        var formato = ImmaginiFoto.Riconosci(dati);
        if (formato == ImmaginiFoto.Formato.Sconosciuto)
            return (null, default, Esiti.Campo(campo, "Sono ammesse solo foto JPEG o WebP"));
        var pulita = ImmaginiFoto.SenzaMetadati(dati, formato);
        return pulita is null
            ? (null, default, Esiti.Campo(campo, "Il file non è una foto valida"))
            : (pulita, formato, null);
    }

    private static async Task<IResult> EliminaAsync(int id, int fotoId, AllestimentiDbContext db, ContestoRichiesta ctx,
        IArchivioFile archivio, TimeProvider clock, ILogger<FotoCommessa> log, CancellationToken ct)
    {
        if (await TrovaAsync(db, ctx, id, ct) is null) return Results.NotFound();
        if (await db.FotoCommesse.FirstOrDefaultAsync(f => f.Id == fotoId && f.CommessaId == id, ct) is not { } f)
            return Results.NotFound();
        if (!Eliminabile(f, ctx, clock.GetUtcNow()))
            return Results.Problem(statusCode: 403,
                title: f.CreatoDaId == ctx.DipendenteId
                    ? "Una foto si elimina entro 24 ore: chiedi all'ufficio"
                    : "Puoi eliminare solo le tue foto");
        db.FotoCommesse.Remove(f);
        await db.SaveChangesAsync(ct);
        await CommesseEndpoints.ProvaEliminaAsync(archivio, f.ChiaveFile, log, ct);
        if (f.ChiaveMiniatura != f.ChiaveFile) await CommesseEndpoints.ProvaEliminaAsync(archivio, f.ChiaveMiniatura, log, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> SpazioAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var totale = await db.FotoCommesse.AsNoTracking().SumAsync(f => (long?)f.Byte, ct) ?? 0;
        var maggiori = await db.FotoCommesse.AsNoTracking().GroupBy(f => f.CommessaId)
            .Select(g => new { CommessaId = g.Key, Byte = g.Sum(f => (long)f.Byte) })
            .OrderByDescending(g => g.Byte).Take(5)
            .Join(db.Commesse, g => g.CommessaId, c => c.Id, (g, c) => new SpazioFotoCommessaDto(c.Id, c.Anno, c.Numero, c.Titolo, g.Byte))
            .ToListAsync(ct);
        return Results.Ok(new SpazioFotoDto(totale, SogliaSpazio, totale > SogliaSpazio,
            [.. maggiori.OrderByDescending(m => m.Byte)]));
    }
}
