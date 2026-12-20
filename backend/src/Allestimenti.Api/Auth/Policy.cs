namespace Allestimenti.Api.Auth;

public static class Policy
{
    public const string Amministratore = "Amministratore";
    /// <summary>Amministratore o Ufficio: le rotte /gestione.</summary>
    public const string Gestione = "Gestione";
    public const string GestorePiattaforma = "GestorePiattaforma";
}
