using Allestimenti.Domain.Contesto;

namespace Allestimenti.Infrastructure.Persistenza;

/// <summary>Per ora nessuna tabella fa riferimento alle unità di misura: lo faranno gli articoli.</summary>
public sealed class VerificaUtilizzo : IVerificaUtilizzo
{
    public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => Task.FromResult(false);
}
