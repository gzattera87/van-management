using System.Globalization;
using System.Text;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Geo;
using Rapportini.Infrastructure.Persistenza;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Rapportini.Api.Funzionalita;

// --- Contratti ---

public record IndirizzoDto(int Id, string? Etichetta, string Via, string Cap, string Comune, string Provincia,
    string IndirizzoCompleto, decimal? Latitudine, decimal? Longitudine, decimal? DistanzaKm, StatoDistanza StatoDistanza,
    DateTimeOffset? DistanzaCalcolataIl, string? NoteAccesso, bool Predefinito, bool Attivo);

public record ClienteDto(int Id, TipoCliente Tipo, string Nome, string? PartitaIva, string? CodiceFiscale, string? CodiceSdi,
    string? Pec, string? Email, string? Telefono, string? Note, bool AddebitaTrasferta, bool DaVerificare, bool Attivo,
    List<IndirizzoDto> Indirizzi);

/// <summary>Indirizzo per gli operatori: niente distanze.</summary>
public record IndirizzoOperatoreDto(int Id, string? Etichetta, string IndirizzoCompleto, decimal? Latitudine,
    decimal? Longitudine, string? NoteAccesso, bool Predefinito);

/// <summary>Cliente per gli operatori: niente dati fiscali, contatti, distanze né AddebitaTrasferta.</summary>
public record ClienteOperatoreDto(int Id, string Nome, List<IndirizzoOperatoreDto> Indirizzi);

public record IndirizzoRequest(string? Etichetta, string Via, string Cap, string Comune, string Provincia,
    string? NoteAccesso, bool? Predefinito, bool? Attivo);

/// <summary>Anagrafica del cliente. <see cref="Indirizzi"/> serve solo alla creazione (PUT la ignora).</summary>
public record ClienteRequest(TipoCliente Tipo, string Nome, string? PartitaIva, string? CodiceFiscale, string? CodiceSdi,
    string? Pec, string? Email, string? Telefono, string? Note, bool? AddebitaTrasferta, bool? Attivo,
    List<IndirizzoRequest>? Indirizzi);

public record SuggerimentoClienteRequest(string Nome, IndirizzoRequest Indirizzo);

/// <summary>Distanza in km (sola andata) → Manuale; null → torna al calcolo automatico.</summary>
public record DistanzaRequest(decimal? DistanzaKm);

public record RicalcoloDto(int Elaborati, int Rimanenti);

// --- Validazione ---

public static class CodiciFiscali
{
    /// <summary>Partita IVA: 11 cifre con carattere di controllo (algoritmo di Luhn).</summary>
    public static bool PartitaIvaValida(string? s)
    {
        if (s is not { Length: 11 } || !s.All(char.IsAsciiDigit)) return false;
        var somma = 0;
        for (var i = 0; i < 10; i++)
        {
            var d = s[i] - '0';
            if (i % 2 == 1) { d *= 2; if (d > 9) d -= 9; }
            somma += d;
        }
        return (10 - somma % 10) % 10 == s[10] - '0';
    }

    // Valori dei caratteri in posizione dispari (1ª, 3ª...) per il controllo del codice fiscale: 0–9 come A–J.
    private static readonly int[] Dispari =
        [1, 0, 5, 7, 9, 13, 15, 17, 19, 21, 2, 4, 18, 20, 11, 3, 6, 8, 12, 14, 16, 10, 22, 25, 24, 23];

    /// <summary>Codice fiscale di persona (16 caratteri con controllo) o di soggetto diverso (11 cifre, come la P.IVA).</summary>
    public static bool CodiceFiscaleValido(string? s)
    {
        if (s is null) return false;
        s = s.ToUpperInvariant();
        if (s.Length == 11) return PartitaIvaValida(s);
        if (s.Length != 16 || !s.All(c => char.IsAsciiDigit(c) || c is >= 'A' and <= 'Z')) return false;
        var somma = 0;
        for (var i = 0; i < 15; i++)
        {
            var v = char.IsAsciiDigit(s[i]) ? s[i] - '0' : s[i] - 'A';
            somma += i % 2 == 0 ? Dispari[v] : v;
        }
        return s[15] == (char)('A' + somma % 26);
    }
}

public sealed class IndirizzoValidator : AbstractValidator<IndirizzoRequest>
{
    public IndirizzoValidator()
    {
        RuleFor(x => x.Etichetta).MaximumLength(60);
        RuleFor(x => x.Via).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Cap).NotEmpty().Matches(@"^\s*\d{5}\s*$").WithMessage("Il CAP ha 5 cifre");
        RuleFor(x => x.Comune).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Provincia).NotEmpty().Matches(@"^\s*[A-Za-z]{2}\s*$").WithMessage("La provincia è la sigla di 2 lettere");
        RuleFor(x => x.NoteAccesso).MaximumLength(500);
    }
}

public sealed class ClienteValidator : AbstractValidator<ClienteRequest>
{
    public ClienteValidator()
    {
        RuleFor(x => x.Tipo).IsInEnum();
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(120);
        RuleFor(x => x.PartitaIva).Must(p => CodiciFiscali.PartitaIvaValida(p!.Trim()))
            .When(x => !string.IsNullOrWhiteSpace(x.PartitaIva))
            .WithMessage("Partita IVA non valida: 11 cifre con carattere di controllo corretto");
        RuleFor(x => x.CodiceFiscale).Must(c => CodiciFiscali.CodiceFiscaleValido(c!.Trim()))
            .When(x => !string.IsNullOrWhiteSpace(x.CodiceFiscale))
            .WithMessage("Codice fiscale non valido");
        RuleFor(x => x.CodiceSdi).Matches(@"^\s*[A-Za-z0-9]{7}\s*$").When(x => !string.IsNullOrWhiteSpace(x.CodiceSdi))
            .WithMessage("Il codice SDI ha 7 caratteri");
        RuleFor(x => x.Pec).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Pec));
        RuleFor(x => x.Email).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Telefono).MaximumLength(30);
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleForEach(x => x.Indirizzi).SetValidator(new IndirizzoValidator());
    }
}

public sealed class SuggerimentoClienteValidator : AbstractValidator<SuggerimentoClienteRequest>
{
    public SuggerimentoClienteValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Indirizzo).NotNull().SetValidator(new IndirizzoValidator());
    }
}

public sealed class DistanzaValidator : AbstractValidator<DistanzaRequest>
{
    public DistanzaValidator()
    {
        RuleFor(x => x.DistanzaKm).Importo(8, 1);
    }
}

// --- Endpoint ---

public static class ClientiEndpoints
{
    private const string UltimoIndirizzo = "Il cliente deve avere almeno un indirizzo attivo";

    /// <summary>/aziende/{aziendaId}/clienti: Operatori e Amministratori.</summary>
    public static void MapClientiOperatore(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (HttpContext http, RapportiniDbContext db, IOptions<JsonOptions> json, CancellationToken ct) =>
        {
            var clienti = await db.Clienti.AsNoTracking().Where(c => c.Attivo).OrderBy(c => c.Nome).ThenBy(c => c.Id)
                .Select(c => new
                {
                    c.Id,
                    c.Nome,
                    Indirizzi = c.Indirizzi.Where(i => i.Attivo).OrderByDescending(i => i.Predefinito).ThenBy(i => i.Id).ToList(),
                })
                .ToListAsync(ct);
            return RispostaConEtag.Json(http, json.Value,
                clienti.Select(c => new ClienteOperatoreDto(c.Id, c.Nome, c.Indirizzi.Select(DtoOperatore).ToList())).ToList());
        });

        // Suggerimento: cliente con il solo nome e un indirizzo, da verificare dall'amministratore.
        g.MapPost("/", async (SuggerimentoClienteRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var c = new Cliente
            {
                Tipo = TipoCliente.Privato,
                Nome = req.Nome.Trim(),
                DaVerificare = ctx.Ruolo != RuoloDipendente.Amministratore,
                CreatoDaId = ctx.DipendenteId,
                ModificatoDaId = ctx.DipendenteId,
            };
            var ind = NuovoIndirizzo(req.Indirizzo);
            ind.Predefinito = true;
            c.Indirizzi.Add(ind);
            await calcolo.CalcolaAsync(ind, await AziendaAsync(db, ctx, ct), true, ct);
            db.Clienti.Add(c);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new ClienteOperatoreDto(c.Id, c.Nome, [DtoOperatore(ind)]));
        }).Valida<SuggerimentoClienteRequest>();

        g.MapPost("/{id:int}/indirizzi", async (int id, IndirizzoRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var c = await db.Clienti.FirstOrDefaultAsync(x => x.Id == id && x.Attivo, ct);
            if (c is null) return Results.NotFound();
            if (ctx.Ruolo != RuoloDipendente.Amministratore) c.DaVerificare = true;
            c.ModificatoDaId = ctx.DipendenteId;
            var ind = await AggiungiIndirizzoAsync(c, req, db, ctx, calcolo, ct);
            return Results.Created((string?)null, DtoOperatore(ind));
        }).Valida<IndirizzoRequest>();
    }

    /// <summary>/aziende/{aziendaId}/admin/clienti.</summary>
    public static void MapClienti(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (string? q, bool? attivi, bool? daVerificare, RapportiniDbContext db, CancellationToken ct) =>
        {
            var query = db.Clienti.AsNoTracking().Include(c => c.Indirizzi).AsQueryable();
            if (attivi is { } a) query = query.Where(c => c.Attivo == a);
            if (daVerificare is { } v) query = query.Where(c => c.DaVerificare == v);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var p = "%" + EscapeLike(Normalizza(q)) + "%";
                query = query.Where(c =>
                    EF.Functions.Like(RapportiniDbContext.SenzaAccenti(c.Nome.ToLower()), p, "\\")
                    || c.Indirizzi.Any(i =>
                        EF.Functions.Like(RapportiniDbContext.SenzaAccenti(i.Comune.ToLower()), p, "\\")
                        || (i.Etichetta != null && EF.Functions.Like(RapportiniDbContext.SenzaAccenti(i.Etichetta.ToLower()), p, "\\"))));
            }
            var clienti = await query.OrderByDescending(c => c.DaVerificare).ThenBy(c => c.Nome).ThenBy(c => c.Id).ToListAsync(ct);
            return clienti.Select(Dto).ToList();
        });

        g.MapGet("/{id:int}", async (int id, RapportiniDbContext db, CancellationToken ct) =>
            await db.Clienti.AsNoTracking().Include(c => c.Indirizzi).FirstOrDefaultAsync(c => c.Id == id, ct) is { } c
                ? Results.Ok(Dto(c))
                : Results.NotFound());

        g.MapPost("/", async (ClienteRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            if (req.Indirizzi is not { Count: > 0 }) return Esiti.Campo("indirizzi", "Serve almeno un indirizzo");

            var c = new Cliente { CreatoDaId = ctx.DipendenteId };
            Applica(c, req, ctx);
            c.Attivo = req.Attivo ?? true;
            // Esattamente un predefinito: quello indicato, altrimenti il primo.
            var predefinito = Math.Max(0, req.Indirizzi.FindIndex(i => i.Predefinito == true));
            var azienda = await AziendaAsync(db, ctx, ct);
            for (var n = 0; n < req.Indirizzi.Count; n++)
            {
                var ind = NuovoIndirizzo(req.Indirizzi[n]);
                ind.Predefinito = n == predefinito;
                c.Indirizzi.Add(ind);
                await calcolo.CalcolaAsync(ind, azienda, true, ct);
            }
            db.Clienti.Add(c);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, Dto(c));
        }).Valida<ClienteRequest>();

        g.MapPut("/{id:int}", async (int id, ClienteRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            var c = await db.Clienti.Include(x => x.Indirizzi).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c is null) return Results.NotFound();
            var attivo = req.Attivo ?? c.Attivo;
            if (attivo && !c.Indirizzi.Any(i => i.Attivo)) return Esiti.Conflitto(UltimoIndirizzo);
            Applica(c, req, ctx);
            c.Attivo = attivo;
            await db.SaveChangesAsync(ct);
            return Results.Ok(Dto(c));
        }).Valida<ClienteRequest>();

        // In uso negli interventi → disattivato (resta nei report); altrimenti cancellato con i suoi indirizzi.
        g.MapDelete("/{id:int}", async (int id, RapportiniDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            var c = await db.Clienti.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c is null) return Results.NotFound();
            if (await verifica.InUsoAsync(TipoAnagrafica.Cliente, id, ct))
            {
                c.Attivo = false;
                c.ModificatoDaId = ctx.DipendenteId;
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.Clienti.Remove(c);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        g.MapPost("/{id:int}/conferma", async (int id, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var c = await db.Clienti.Include(x => x.Indirizzi).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c is null) return Results.NotFound();
            c.DaVerificare = false;
            c.ModificatoDaId = ctx.DipendenteId;
            await db.SaveChangesAsync(ct);
            return Results.Ok(Dto(c));
        });

        // Il cliente {id} (di solito un suggerimento) confluisce in {destinazioneId} e viene eliminato, insieme ai suoi
        // interventi: 409 se qualcuno cade in un mese chiuso, che non si può toccare.
        g.MapPost("/{id:int}/unisci-a/{destinazioneId:int}", async (int id, int destinazioneId, RapportiniDbContext db,
            ContestoRichiesta ctx, IStatoPeriodo periodo, TimeProvider clock, CancellationToken ct) =>
        {
            if (id == destinazioneId) return Esiti.Campo("destinazioneId", "Scegli un cliente diverso");
            var origine = await db.Clienti.FirstOrDefaultAsync(x => x.Id == id, ct);
            var dest = await db.Clienti.FirstOrDefaultAsync(x => x.Id == destinazioneId, ct);
            if (origine is null || dest is null) return Results.NotFound();

            var mesi = await db.Interventi.Where(i => i.ClienteId == id)
                .Select(i => new { i.Data.Year, i.Data.Month }).Distinct().ToListAsync(ct);
            foreach (var m in mesi)
                if (!await periodo.PuoModificareAsync(new DateOnly(m.Year, m.Month, 1), ctx.Ruolo, ct))
                    return Esiti.Conflitto("Il cliente ha interventi in un mese chiuso: riapri il mese per unirlo");

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // ClienteId fa parte della chiave alternativa (AziendaId, ClienteId, Id): EF non lo lascia modificare
            // sull'entità tracciata, quindi lo spostamento è un UPDATE diretto (gli Id degli indirizzi restano).
            // Gli interventi seguono i loro indirizzi: la FK Interventi → IndirizziClienti è ON UPDATE CASCADE.
            await db.IndirizziClienti.Where(i => i.ClienteId == id).ExecuteUpdateAsync(s => s
                .SetProperty(i => i.ClienteId, destinazioneId)
                .SetProperty(i => i.Predefinito, false)
                .SetProperty(i => i.ModificatoIl, clock.GetUtcNow()), ct);
            await db.Entry(dest).Collection(x => x.Indirizzi).LoadAsync(ct);
            dest.ModificatoDaId = ctx.DipendenteId;
            await db.SaveChangesAsync(ct);

            if (!dest.Indirizzi.Any(i => i.Attivo && i.Predefinito)
                && dest.Indirizzi.Where(i => i.Attivo).OrderBy(i => i.Id).FirstOrDefault() is { } nuovo)
            {
                nuovo.Predefinito = true;
                await db.SaveChangesAsync(ct);
            }

            db.Clienti.Remove(origine);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(Dto(dest));
        });

        g.MapPost("/{id:int}/indirizzi", async (int id, IndirizzoRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var c = await db.Clienti.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c is null) return Results.NotFound();
            c.ModificatoDaId = ctx.DipendenteId;
            var ind = await AggiungiIndirizzoAsync(c, req, db, ctx, calcolo, ct);
            return Results.Created((string?)null, Dto(ind));
        }).Valida<IndirizzoRequest>();
    }

    /// <summary>/aziende/{aziendaId}/admin/indirizzi.</summary>
    public static void MapIndirizzi(this RouteGroupBuilder g)
    {
        g.MapPut("/{id:int}", async (int id, IndirizzoRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var ind = await db.IndirizziClienti.Include(i => i.Cliente).FirstOrDefaultAsync(i => i.Id == id, ct);
            if (ind is null) return Results.NotFound();
            var altriAttivi = await AltriAttiviAsync(db, ind, ct);

            var attivo = req.Attivo ?? ind.Attivo;
            if (!attivo && ind.Attivo && ind.Cliente!.Attivo && altriAttivi.Count == 0) return Esiti.Conflitto(UltimoIndirizzo);

            IndirizzoCliente? predefinito = null;
            if (attivo && (req.Predefinito == true || !altriAttivi.Any(i => i.Predefinito)))
            {
                if (!ind.Predefinito || !ind.Attivo) predefinito = ind;
            }
            else if (!attivo && ind.Predefinito)
            {
                ind.Predefinito = false;
                predefinito = altriAttivi.FirstOrDefault();
            }

            var cambiato = CalcoloDistanzaService.IndirizzoCambiato(ind, req.Via, req.Cap, req.Comune, req.Provincia);
            CopiaIndirizzo(ind, req);
            ind.Attivo = attivo;
            if (cambiato)
            {
                CalcoloDistanzaService.Invalida(ind);
                await calcolo.CalcolaAsync(ind, await AziendaAsync(db, ctx, ct), true, ct);
            }
            ind.Cliente!.ModificatoDaId = ctx.DipendenteId;
            await SalvaConPredefinitoAsync(db, ind.ClienteId, predefinito, ct);
            return Results.Ok(Dto(ind));
        }).Valida<IndirizzoRequest>();

        // In uso negli interventi → disattivato; altrimenti cancellato. L'ultimo attivo di un cliente attivo → 409.
        g.MapDelete("/{id:int}", async (int id, RapportiniDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            var ind = await db.IndirizziClienti.Include(i => i.Cliente).FirstOrDefaultAsync(i => i.Id == id, ct);
            if (ind is null) return Results.NotFound();
            var altriAttivi = await AltriAttiviAsync(db, ind, ct);
            if (ind.Attivo && ind.Cliente!.Attivo && altriAttivi.Count == 0) return Esiti.Conflitto(UltimoIndirizzo);

            var predefinito = ind.Predefinito && ind.Attivo ? altriAttivi.FirstOrDefault() : null;
            ind.Cliente!.ModificatoDaId = ctx.DipendenteId;
            if (await verifica.InUsoAsync(TipoAnagrafica.IndirizzoCliente, id, ct))
            {
                ind.Attivo = false;
                ind.Predefinito = false;
                await SalvaConPredefinitoAsync(db, ind.ClienteId, predefinito, ct);
                return Results.Ok(new { disattivato = true });
            }
            db.IndirizziClienti.Remove(ind);
            await SalvaConPredefinitoAsync(db, ind.ClienteId, predefinito, ct);
            return Results.NoContent();
        });

        g.MapPut("/{id:int}/distanza", async (int id, DistanzaRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var ind = await db.IndirizziClienti.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (ind is null) return Results.NotFound();
            if (req.DistanzaKm is { } km)
            {
                ind.StatoDistanza = StatoDistanza.Manuale;
                ind.DistanzaKm = km;
            }
            else if (ind.StatoDistanza == StatoDistanza.Manuale)
            {
                // "Torna al calcolo automatico": le coordinate restano, si ricalcola solo la distanza.
                ind.StatoDistanza = StatoDistanza.DaCalcolare;
                ind.DistanzaKm = null;
                await calcolo.CalcolaAsync(ind, await AziendaAsync(db, ctx, ct), false, ct);
            }
            await db.SaveChangesAsync(ct);
            return Results.Ok(Dto(ind));
        }).Valida<DistanzaRequest>();

        g.MapPost("/{id:int}/ricalcola", async (int id, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var ind = await db.IndirizziClienti.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (ind is null) return Results.NotFound();
            await calcolo.CalcolaAsync(ind, await AziendaAsync(db, ctx, ct), true, ct);
            await db.SaveChangesAsync(ct);
            return Results.Ok(Dto(ind));
        });
    }

    // --- Indirizzi: creazione e predefinito ---

    private static async Task<IndirizzoCliente> AggiungiIndirizzoAsync(Cliente c, IndirizzoRequest req,
        RapportiniDbContext db, ContestoRichiesta ctx, CalcoloDistanzaService calcolo, CancellationToken ct)
    {
        var ind = NuovoIndirizzo(req);
        ind.AziendaId = c.AziendaId;
        ind.ClienteId = c.Id;
        var haPredefinito = await db.IndirizziClienti.AnyAsync(i => i.ClienteId == c.Id && i.Attivo && i.Predefinito, ct);
        await calcolo.CalcolaAsync(ind, await AziendaAsync(db, ctx, ct), true, ct);
        db.IndirizziClienti.Add(ind);
        await SalvaConPredefinitoAsync(db, c.Id, req.Predefinito == true || !haPredefinito ? ind : null, ct);
        return ind;
    }

    /// <summary>
    /// Salva; con <paramref name="predefinito"/> prima toglie il flag a tutti gli indirizzi del cliente e poi lo
    /// assegna, in due passi nella stessa transazione (l'indice unico parziale è verificato riga per riga).
    /// </summary>
    private static async Task SalvaConPredefinitoAsync(RapportiniDbContext db, int clienteId, IndirizzoCliente? predefinito,
        CancellationToken ct)
    {
        if (predefinito is null)
        {
            await db.SaveChangesAsync(ct);
            return;
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var i in await db.IndirizziClienti.Where(i => i.ClienteId == clienteId && i.Predefinito).ToListAsync(ct))
            i.Predefinito = false;
        predefinito.Predefinito = false;
        await db.SaveChangesAsync(ct);
        predefinito.Predefinito = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static Task<List<IndirizzoCliente>> AltriAttiviAsync(RapportiniDbContext db, IndirizzoCliente ind, CancellationToken ct)
        => db.IndirizziClienti.Where(i => i.ClienteId == ind.ClienteId && i.Id != ind.Id && i.Attivo)
            .OrderByDescending(i => i.Predefinito).ThenBy(i => i.Id).ToListAsync(ct);

    internal static IndirizzoCliente NuovoIndirizzo(IndirizzoRequest req)
    {
        var ind = new IndirizzoCliente { Attivo = true };
        CopiaIndirizzo(ind, req);
        return ind;
    }

    private static void CopiaIndirizzo(IndirizzoCliente ind, IndirizzoRequest req)
    {
        ind.Etichetta = Vuoto(req.Etichetta);
        ind.Via = req.Via.Trim();
        ind.Cap = req.Cap.Trim();
        ind.Comune = req.Comune.Trim();
        ind.Provincia = req.Provincia.Trim().ToUpperInvariant();
        ind.NoteAccesso = Vuoto(req.NoteAccesso);
    }

    internal static void Applica(Cliente c, ClienteRequest req, ContestoRichiesta ctx)
    {
        c.Tipo = req.Tipo;
        c.Nome = req.Nome.Trim();
        c.PartitaIva = Vuoto(req.PartitaIva);
        c.CodiceFiscale = Vuoto(req.CodiceFiscale)?.ToUpperInvariant();
        c.CodiceSdi = Vuoto(req.CodiceSdi)?.ToUpperInvariant();
        c.Pec = Vuoto(req.Pec);
        c.Email = Vuoto(req.Email);
        c.Telefono = Vuoto(req.Telefono);
        c.Note = Vuoto(req.Note);
        c.AddebitaTrasferta = req.AddebitaTrasferta ?? c.AddebitaTrasferta;
        c.ModificatoDaId = ctx.DipendenteId;
    }

    private static Task<Azienda> AziendaAsync(RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct)
        => db.Aziende.FirstAsync(a => a.Id == ctx.AziendaId, ct);

    // --- Ricerca ---

    /// <summary>Minuscole e senza accenti, come immutable_unaccent(lower(...)) lato database.</summary>
    public static string Normalizza(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static string? Vuoto(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // --- Mappature ---

    public static IndirizzoDto Dto(IndirizzoCliente i) => new(i.Id, i.Etichetta, i.Via, i.Cap, i.Comune, i.Provincia,
        i.IndirizzoCompleto, i.Latitudine, i.Longitudine, i.DistanzaKm, i.StatoDistanza, i.DistanzaCalcolataIl,
        i.NoteAccesso, i.Predefinito, i.Attivo);

    public static ClienteDto Dto(Cliente c) => new(c.Id, c.Tipo, c.Nome, c.PartitaIva, c.CodiceFiscale, c.CodiceSdi,
        c.Pec, c.Email, c.Telefono, c.Note, c.AddebitaTrasferta, c.DaVerificare, c.Attivo,
        c.Indirizzi.OrderByDescending(i => i.Attivo).ThenByDescending(i => i.Predefinito).ThenBy(i => i.Id).Select(Dto).ToList());

    private static IndirizzoOperatoreDto DtoOperatore(IndirizzoCliente i)
        => new(i.Id, i.Etichetta, i.IndirizzoCompleto, i.Latitudine, i.Longitudine, i.NoteAccesso, i.Predefinito);
}

/// <summary>/aziende/{aziendaId}/admin/distanze: ricalcolo a blocchi guidato dall'app (Cloud Run scala a zero).</summary>
public static class DistanzeEndpoints
{
    public const int BloccoPredefinito = 20;
    public const int BloccoMassimo = 50;

    /// <summary>Indirizzi attivi non manuali da calcolare o calcolati prima dell'ultimo cambio di sede.</summary>
    public static IQueryable<IndirizzoCliente> DaRicalcolare(RapportiniDbContext db, Azienda a)
    {
        var sedeIl = a.SedeModificataIl;
        return db.IndirizziClienti.Where(i => i.Attivo && i.StatoDistanza != StatoDistanza.Manuale
            && (i.StatoDistanza == StatoDistanza.DaCalcolare || i.DistanzaCalcolataIl == null
                || (sedeIl != null && i.DistanzaCalcolataIl < sedeIl)));
    }

    public static void MapDistanze(this RouteGroupBuilder g)
    {
        g.MapPost("/ricalcola", async (int? blocco, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, CancellationToken ct) =>
        {
            var a = await db.Aziende.FirstAsync(x => x.Id == ctx.AziendaId, ct);
            if (CalcoloDistanzaService.Sede(a) is null)
                return Esiti.Conflitto("Imposta prima l'indirizzo della sede: la posizione non è stata trovata");

            var n = Math.Clamp(blocco ?? BloccoPredefinito, 1, BloccoMassimo);
            var lotto = await DaRicalcolare(db, a).OrderBy(i => i.Id).Take(n).ToListAsync(ct);
            var elaborati = 0;
            foreach (var i in lotto)
            {
                if (!await calcolo.CalcolaAsync(i, a, false, ct))
                {
                    // Servizio giù: si salva quanto fatto e si ferma l'app (altrimenti ripeterebbe all'infinito).
                    await db.SaveChangesAsync(ct);
                    return Results.Problem(statusCode: 503, title: "Servizio geografico non disponibile, riprova più tardi");
                }
                elaborati++;
            }
            await db.SaveChangesAsync(ct);
            return Results.Ok(new RicalcoloDto(elaborati, await DaRicalcolare(db, a).CountAsync(ct)));
        });
    }
}
