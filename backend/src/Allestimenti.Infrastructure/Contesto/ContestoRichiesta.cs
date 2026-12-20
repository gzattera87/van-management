using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Infrastructure.Contesto;

/// <summary>Implementazione scoped (una per richiesta) dei contesti correnti.</summary>
public sealed class ContestoRichiesta : IAziendaCorrente, IDipendenteCorrente, IUtenteCorrente
{
    public int Id => DipendenteId;
    int IAziendaCorrente.Id => AziendaId;
    public int AziendaId { get; private set; }
    public bool Impostata => AziendaId != 0;

    public int DipendenteId { get; private set; }
    public RuoloDipendente Ruolo { get; private set; }
    public bool RegistraOre { get; private set; }

    public int UtenteId { get; private set; }
    int IUtenteCorrente.Id => UtenteId;
    public string Email { get; private set; } = "";
    public bool GestorePiattaforma { get; private set; }

    public void ImpostaUtente(int id, string email, bool gestore)
    {
        UtenteId = id; Email = email; GestorePiattaforma = gestore;
    }

    public void ImpostaAzienda(int aziendaId, int dipendenteId, RuoloDipendente ruolo, bool registraOre)
    {
        AziendaId = aziendaId; DipendenteId = dipendenteId; Ruolo = ruolo; RegistraOre = registraOre;
    }
}
