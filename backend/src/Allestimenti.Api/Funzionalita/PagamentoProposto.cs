using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>
/// Da dove vengono condizione e modalità di un documento di vendita, scelte separatamente:
/// preventivo (commesse) → cliente → predefinita. Un valore disattivato si salta se viene dal cliente, ma resta valido
/// se viene dal preventivo: è un accordo già preso.
/// </summary>
public static class PagamentoProposto
{
    /// <param name="preventivoId">Il preventivo accettato della commessa; per una variante, quello principale.</param>
    public static async Task<(CondizionePagamento? Condizione, ModalitaPagamento? Modalita)> VenditaAsync(
        AllestimentiDbContext db, int soggettoId, int? preventivoId, CancellationToken ct)
    {
        var accordo = preventivoId is { } pid
            ? await db.Preventivi.AsNoTracking().Where(p => p.Id == pid)
                .Select(p => new { p.CondizionePagamentoId, p.ModalitaPagamentoId }).FirstOrDefaultAsync(ct)
            : null;
        var cliente = await db.Soggetti.AsNoTracking().Where(s => s.Id == soggettoId)
            .Select(s => new { s.CondizioneVenditaId, s.ModalitaVenditaId }).FirstOrDefaultAsync(ct);

        var condizioni = db.CondizioniPagamento.AsNoTracking();
        var condizione =
            (accordo?.CondizionePagamentoId is { } ac ? await condizioni.FirstOrDefaultAsync(c => c.Id == ac, ct) : null)
            ?? (cliente?.CondizioneVenditaId is { } cc ? await condizioni.FirstOrDefaultAsync(c => c.Id == cc && c.Attivo, ct) : null)
            ?? await condizioni.FirstOrDefaultAsync(c => c.Predefinita, ct);

        var tutte = db.ModalitaPagamento.AsNoTracking();
        var modalita =
            (accordo?.ModalitaPagamentoId is { } am ? await tutte.FirstOrDefaultAsync(m => m.Id == am, ct) : null)
            ?? (cliente?.ModalitaVenditaId is { } cm ? await tutte.FirstOrDefaultAsync(m => m.Id == cm && m.Attivo, ct) : null)
            ?? await tutte.FirstOrDefaultAsync(m => m.Predefinita, ct);
        return (condizione, modalita);
    }

    // --- Copia sul documento ---

    public static void Imposta(Preventivo x, CondizionePagamento? c)
    {
        x.CondizionePagamentoId = c?.Id;
        x.CondizioneDescrizione = c?.Testo;
    }

    public static void Imposta(Preventivo x, ModalitaPagamento? m)
    {
        x.ModalitaPagamentoId = m?.Id;
        x.ModalitaNome = m?.Nome;
    }

    public static void Imposta(Fattura f, CondizionePagamento? c)
    {
        f.CondizionePagamentoId = c?.Id;
        f.CondizioneDescrizione = c?.Testo;
    }

    public static void Imposta(Fattura f, ModalitaPagamento? m)
    {
        f.ModalitaPagamentoId = m?.Id;
        f.ModalitaNome = m?.Nome;
        f.ModalitaPagamento = m?.Codice ?? "MP05";
    }

    // --- Scelte indicate nella richiesta ---

    /// <summary>
    /// La condizione richiesta, se diversa da quella attuale: deve essere dell'azienda e attiva. Errore nullo e valore
    /// nullo: non c'è niente da cambiare.
    /// </summary>
    public static async Task<(CondizionePagamento? Valore, IResult? Errore)> CondizioneAsync(AllestimentiDbContext db,
        int? richiesta, int? attuale, string campo, CancellationToken ct)
    {
        if (richiesta is not { } id || id == attuale) return (null, null);
        return await db.CondizioniPagamento.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.Attivo, ct) is { } c
            ? (c, null)
            : (null, Esiti.Campo(campo, "Condizione di pagamento non valida"));
    }

    public static async Task<(ModalitaPagamento? Valore, IResult? Errore)> ModalitaAsync(AllestimentiDbContext db,
        int? richiesta, int? attuale, string campo, CancellationToken ct)
    {
        if (richiesta is not { } id || id == attuale) return (null, null);
        return await db.ModalitaPagamento.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id && m.Attivo, ct) is { } m
            ? (m, null)
            : (null, Esiti.Campo(campo, "Modalità di pagamento non valida"));
    }
}
