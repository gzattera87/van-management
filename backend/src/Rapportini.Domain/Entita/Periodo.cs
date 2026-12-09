namespace Rapportini.Domain.Entita;

/// <summary>Stato di un mese di un'azienda; un mese senza record è Aperto.</summary>
public enum StatoPeriodo : short
{
    /// <summary>Tutti modificano i propri interventi.</summary>
    Aperto = 1,
    /// <summary>Solo l'amministratore modifica: si controllano anomalie e importi.</summary>
    InVerifica = 2,
    /// <summary>Sola lettura per tutti, finché non viene riaperto.</summary>
    Chiuso = 3,
}

public enum StatoFatturazione : short
{
    DaFatturare = 1,
    Fatturato = 2,
    /// <summary>Omaggio, garanzia...: il cliente non va fatturato per quel mese.</summary>
    NonDaFatturare = 3,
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
    /// <summary>Chiavi stabili delle anomalie che l'amministratore ha scelto di ignorare.</summary>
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
    public Dipendente? Dipendente { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
}

/// <summary>
/// Totali di un cliente in un mese chiuso (snapshot alla chiusura) e stato di fatturazione. Alla richiusura i totali
/// si riscrivono; stato, numero, data e totale fatturato restano.
/// </summary>
public class ReportClienteMese : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int PeriodoMensileId { get; set; }
    public PeriodoMensile? PeriodoMensile { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public int Minuti { get; set; }
    public decimal ImportoManodopera { get; set; }
    public decimal ImportoAttrezzature { get; set; }
    public decimal ImportoTrasferta { get; set; }
    public decimal Imponibile { get; set; }
    /// <summary>Contratto di canone applicato nel mese (null = cliente non a canone).</summary>
    public int? ContrattoCanoneId { get; set; }
    public ContrattoCanone? ContrattoCanone { get; set; }
    /// <summary>Canone del mese; con un canone, <see cref="Imponibile"/> = canone + <see cref="ImportoExtra"/>.</summary>
    public decimal ImportoCanone { get; set; }
    /// <summary>Voci non comprese nel canone, valorizzate a consuntivo (solo clienti a canone).</summary>
    public decimal ImportoExtra { get; set; }
    /// <summary>Valore a consuntivo di quanto compreso nel canone: solo per l'amministratore, mai nel PDF.</summary>
    public decimal? ValoreConsuntivoCompreso { get; set; }
    /// <summary>L'amministratore ha cambiato l'importo del canone del mese (rateo, sconto): la chiusura non lo ricalcola.</summary>
    public bool CanoneModificato { get; set; }
    public decimal AliquotaIva { get; set; }
    public decimal Iva { get; set; }
    public decimal Totale { get; set; }
    public StatoFatturazione StatoFatturazione { get; set; } = StatoFatturazione.DaFatturare;
    public string? NumeroFattura { get; set; }
    public DateOnly? DataFattura { get; set; }
    /// <summary>Totale al momento in cui il cliente è stato segnato Fatturato.</summary>
    public decimal? TotaleFatturato { get; set; }
    public string? NoteFatturazione { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    public bool TotaleCambiato => StatoFatturazione == StatoFatturazione.Fatturato && TotaleFatturato is { } f && f != Totale;

    /// <summary>IVA sull'imponibile del cliente, arrotondata a 2 decimali.</summary>
    public static decimal CalcolaIva(decimal imponibile, decimal aliquota)
        => Math.Round(imponibile * aliquota / 100m, 2, MidpointRounding.AwayFromZero);
}
