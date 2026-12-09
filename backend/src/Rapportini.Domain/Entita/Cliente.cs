namespace Rapportini.Domain.Entita;

public enum TipoCliente : short
{
    Privato = 1,
    Azienda = 2,
    Condominio = 3,
    Ente = 4,
}

public enum StatoDistanza : short
{
    /// <summary>Da calcolare: servizio non raggiungibile, sede senza coordinate o sede cambiata.</summary>
    DaCalcolare = 1,
    Calcolata = 2,
    /// <summary>Inserita dall'amministratore: i calcoli automatici non la sovrascrivono.</summary>
    Manuale = 3,
    /// <summary>Il servizio geografico non ha trovato l'indirizzo.</summary>
    NonTrovato = 4,
}

/// <summary>Cliente presso cui si fanno gli interventi; ha uno o più indirizzi.</summary>
public class Cliente : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public TipoCliente Tipo { get; set; } = TipoCliente.Privato;
    /// <summary>Nome e cognome o ragione sociale.</summary>
    public string Nome { get; set; } = "";
    public string? PartitaIva { get; set; }
    public string? CodiceFiscale { get; set; }
    public string? CodiceSdi { get; set; }
    public string? Pec { get; set; }
    public string? Email { get; set; }
    public string? Telefono { get; set; }
    public string? Note { get; set; }
    public bool AddebitaTrasferta { get; set; } = true;
    /// <summary>Suggerito da un operatore: l'amministratore deve confermarlo o unirlo a un cliente esistente.</summary>
    public bool DaVerificare { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    public List<IndirizzoCliente> Indirizzi { get; set; } = [];
}

/// <summary>Luogo di intervento di un cliente, con la distanza stradale dalla sede (sola andata).</summary>
public class IndirizzoCliente : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public string? Etichetta { get; set; }
    /// <summary>Via e numero civico.</summary>
    public string Via { get; set; } = "";
    public string Cap { get; set; } = "";
    public string Comune { get; set; } = "";
    public string Provincia { get; set; } = "";
    public decimal? Latitudine { get; set; }
    public decimal? Longitudine { get; set; }
    public decimal? DistanzaKm { get; set; }
    public StatoDistanza StatoDistanza { get; set; } = StatoDistanza.DaCalcolare;
    public DateTimeOffset? DistanzaCalcolataIl { get; set; }
    public string? NoteAccesso { get; set; }
    public bool Predefinito { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    public string IndirizzoCompleto => $"{Via}, {Cap} {Comune} ({Provincia})";
}
