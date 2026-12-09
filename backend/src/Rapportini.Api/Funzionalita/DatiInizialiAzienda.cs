using Rapportini.Domain.Contesto;

namespace Rapportini.Api.Funzionalita;

/// <summary>Per ora vuoto: add-anagrafiche aggiungerà attività e attrezzature di esempio.</summary>
public sealed class DatiInizialiAzienda : IDatiInizialiAzienda
{
    public Task CreaAsync(int aziendaId, CancellationToken ct) => Task.CompletedTask;
}
