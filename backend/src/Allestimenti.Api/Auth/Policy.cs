namespace Allestimenti.Api.Auth;

public static class Policy
{
    public const string Amministratore = "Amministratore";
    /// <summary>Amministratore o Ufficio: le rotte /gestione.</summary>
    public const string Gestione = "Gestione";
    public const string GestorePiattaforma = "GestorePiattaforma";
    /// <summary>Cloud Scheduler: le rotte /internal.</summary>
    public const string Scheduler = "Scheduler";
}
