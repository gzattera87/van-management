using Rapportini.Domain.Entita;

namespace Rapportini.Domain.Contesto;

/// <summary>
/// Dice se gli interventi di una data si possono ancora creare, modificare o eliminare (mese aperto).
/// add-chiusura-mensile fornirà l'implementazione con i periodi mensili; fino ad allora ogni mese è aperto.
/// </summary>
public interface IStatoPeriodo
{
    Task<bool> PuoModificareAsync(DateOnly data, RuoloDipendente ruolo, CancellationToken ct);
}

/// <summary>Nessuna chiusura mensile: tutto è modificabile.</summary>
public sealed class PeriodoSempreAperto : IStatoPeriodo
{
    public Task<bool> PuoModificareAsync(DateOnly data, RuoloDipendente ruolo, CancellationToken ct) => Task.FromResult(true);
}
