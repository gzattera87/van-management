namespace Allestimenti.Domain.Entita;

public enum TipoAssenza : short { Ferie = 1, Permesso = 2, Malattia = 3, Infortunio = 4, Altro = 5 }

/// <summary>Stato di un mese di un'azienda; un mese senza record è Aperto.</summary>
public enum StatoPeriodo : short
{
    /// <summary>Tutti modificano le proprie ore.</summary>
    Aperto = 1,
    /// <summary>Solo l'Amministratore modifica: si controllano le anomalie.</summary>
    InVerifica = 2,
    /// <summary>Sola lettura per tutti, finché non viene riaperto.</summary>
    Chiuso = 3,
}

/// <summary>
/// Una riga, un'attività: ore di un dipendente in una data, su una commessa (e fase) oppure su un'attività interna
/// (senza commessa, con le note obbligatorie).
/// </summary>
public class RegistrazioneOre : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public DateOnly Data { get; set; }
    public int? CommessaId { get; set; }
    /// <summary>Appartiene alla commessa; con una fase la commessa è sempre valorizzata.</summary>
    public int? FaseId { get; set; }
    public int? TipoLavorazioneId { get; set; }
    public int Minuti { get; set; }
    public string? Note { get; set; }
    /// <summary>Chiave generata dal dispositivo: un invio ripetuto non crea una seconda registrazione.</summary>
    public Guid? ChiaveClient { get; set; }
    /// <summary>Lavoro pianificato da cui sono state registrate le ore.</summary>
    public int? LavoroPianificatoId { get; set; }
    /// <summary>Costo orario in vigore quel giorno; scritto alla chiusura del mese, svuotato alla riapertura.</summary>
    public decimal? CostoOrarioApplicato { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>
/// Giornata o ore non lavorate di un dipendente in una data: serve al prospetto per il consulente e a non segnalare come
/// "giorno senza ore" chi era assente. Una giornata intera vale le ore giornaliere del dipendente.
/// </summary>
public class Assenza : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public DateOnly Data { get; set; }
    public TipoAssenza Tipo { get; set; }
    public bool GiornataIntera { get; set; }
    /// <summary>Solo per le assenze a ore (null se <see cref="GiornataIntera"/>).</summary>
    public int? Minuti { get; set; }
    public string? Note { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    /// <summary>Minuti che l'assenza vale nel prospetto.</summary>
    public int MinutiEffettivi(decimal oreGiornata) => GiornataIntera ? MinutiGiornata(oreGiornata) : Minuti ?? 0;

    public static int MinutiGiornata(decimal oreGiornata) => (int)Math.Round(oreGiornata * 60m, MidpointRounding.AwayFromZero);
}

/// <summary>Mese di un'azienda con il suo stato; si crea alla prima transizione (o al primo "ignora").</summary>
public class PeriodoMensile : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public short Anno { get; set; }
    public short Mese { get; set; }
    public StatoPeriodo Stato { get; set; } = StatoPeriodo.Aperto;
    public DateTimeOffset? ChiusoIl { get; set; }
    public int? ChiusoDaId { get; set; }
    /// <summary>Chiavi stabili delle anomalie che l'Amministratore ha scelto di ignorare.</summary>
    public List<string> AnomalieIgnorate { get; set; } = [];
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RegistroPeriodo> Registro { get; set; } = [];

    public static (DateOnly Dal, DateOnly Al) Intervallo(int anno, int mese)
    {
        var dal = new DateOnly(anno, mese, 1);
        return (dal, dal.AddMonths(1).AddDays(-1));
    }
}

/// <summary>Transizione di stato di un mese: chi, quando e (per la riapertura) perché. Eredita l'azienda dal periodo.</summary>
public class RegistroPeriodo
{
    public int Id { get; set; }
    public int PeriodoMensileId { get; set; }
    public StatoPeriodo DaStato { get; set; }
    public StatoPeriodo AStato { get; set; }
    public string? Motivo { get; set; }
    public int DipendenteId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
}
