using Rapportini.Domain.Geo;

namespace Rapportini.Domain.Pianificazione;

/// <summary>Voce della lista lavori ancora da pianificare.</summary>
public sealed record VoceDaPianificare(int Id, int MinutiResidui, DateOnly? NonPrimaDel = null, DateOnly? EntroIl = null,
    int? DipendentePreferitoId = null, Coordinate? Posizione = null);

/// <summary>Un dipendente in un giorno: capienza ancora libera e fine dell'ultimo lavoro con ora già pianificato.</summary>
public sealed record GiornataDipendente(int DipendenteId, DateOnly Data, int MinutiLiberi, TimeOnly? FineUltimoLavoro = null);

/// <param name="Al">Ultimo giorno pianificabile (il venerdì della settimana).</param>
/// <param name="Passo">Arrotondamento delle durate in minuti.</param>
public sealed record InputSimulazione(DateOnly Oggi, DateOnly Al, IReadOnlyList<VoceDaPianificare> Voci,
    IReadOnlyList<GiornataDipendente> Giornate, Coordinate? Sede, int Passo, TimeOnly OraInizio);

public enum SegnalazioneProposta { Scaduta, NonAlPreferito, PosizioneSconosciuta }

public enum MotivoNonCollocata { InizioDopoLaSettimana, CapienzaInsufficienteEntroScadenza, CapienzaInsufficiente, AnagraficaDisattivata, ResiduoSottoIlPasso }

/// <param name="Ordine">Posizione nel giro della giornata del dipendente, da 0.</param>
public sealed record PropostaSimulata(int VoceId, DateOnly Data, TimeOnly OraInizio, int DipendenteId, int Minuti,
    short Ordine, List<SegnalazioneProposta> Segnalazioni);

public sealed record NonCollocata(int VoceId, int Minuti, MotivoNonCollocata Motivo);

public sealed record RisultatoSimulazione(List<PropostaSimulata> Proposte, List<NonCollocata> NonCollocate);
