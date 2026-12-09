using Rapportini.Domain.Entita;

namespace Rapportini.Domain.Contesto;

/// <summary>
/// Stato del mese di una data nell'azienda corrente: dice se gli interventi di quella data si possono ancora creare,
/// modificare o eliminare. Lo usano gli interventi (anche per lo spostamento di data) e, con add-inserimento-rapido,
/// la copia giornata e le proposte di squadra.
/// </summary>
public interface IStatoPeriodo
{
    Task<StatoPeriodo> StatoDiAsync(DateOnly data, CancellationToken ct);

    /// <summary>Dimentica gli stati letti: da chiamare dopo una transizione nella stessa richiesta.</summary>
    void Invalida();
}

public static class RegolePeriodo
{
    public const string InVerificaOperatore = "Il mese è in verifica: chiedi all'amministratore";
    public const string Chiuso = "Il mese è chiuso: riaprilo per modificarlo";

    /// <summary>Aperto: tutti; InVerifica: solo l'amministratore; Chiuso: nessuno.</summary>
    public static bool PuoModificare(StatoPeriodo stato, RuoloDipendente ruolo) => stato switch
    {
        StatoPeriodo.Aperto => true,
        StatoPeriodo.InVerifica => ruolo == RuoloDipendente.Amministratore,
        _ => false,
    };

    /// <summary>Messaggio del 409 quando la modifica non è consentita, altrimenti null.</summary>
    public static string? MotivoBlocco(StatoPeriodo stato, RuoloDipendente ruolo)
        => PuoModificare(stato, ruolo) ? null : stato == StatoPeriodo.Chiuso ? Chiuso : InVerificaOperatore;

    public static async Task<bool> PuoModificareAsync(this IStatoPeriodo p, DateOnly data, RuoloDipendente ruolo, CancellationToken ct)
        => PuoModificare(await p.StatoDiAsync(data, ct), ruolo);

    public static async Task<string?> MotivoBloccoAsync(this IStatoPeriodo p, DateOnly data, RuoloDipendente ruolo, CancellationToken ct)
        => MotivoBlocco(await p.StatoDiAsync(data, ct), ruolo);
}
