namespace Allestimenti.Domain;

/// <summary>Un materiale dell'allestimento.</summary>
/// <param name="Prelevato">Netto dei resi; conta solo per gli articoli a magazzino.</param>
/// <param name="PesoKg">Null = sconosciuto, diverso da 0.</param>
public record ComponentePeso(string Descrizione, decimal Previsto, decimal Prelevato, bool AMagazzino, decimal? PesoKg);

public record MasseVeicolo(int? MassaMassimaKg, int? MassaInOrdineDiMarciaKg, short? PostiOmologati, int? LunghezzaMm);

/// <param name="RiservaKg">Quella usata: la correzione a mano, altrimenti la proposta.</param>
/// <param name="PortataResiduaKg">Negativa = portata superata; null se mancano dati del veicolo.</param>
/// <param name="SenzaPeso">Componenti esclusi dalla stima.</param>
/// <param name="DatiMancanti">Dati da completare nella scheda del veicolo.</param>
public record RisultatoPeso(decimal PesoKg, int? RiservaPropostaKg, int? RiservaKg, decimal? PortataResiduaKg,
    IReadOnlyList<string> SenzaPeso, IReadOnlyList<string> DatiMancanti);

/// <summary>Stima di controllo del peso dell'allestimento (design D3 di add-fascicolo-collaudo): vale la pesata.</summary>
public static class CalcolatorePeso
{
    /// <param name="completata">Finché la commessa non è Completata conta il previsto, se maggiore del prelevato.</param>
    public static RisultatoPeso Calcola(IEnumerable<ComponentePeso> componenti, bool completata, MasseVeicolo veicolo,
        int? riservaCorretta = null)
    {
        decimal peso = 0;
        var senzaPeso = new List<string>();
        foreach (var c in componenti)
        {
            var quantita = !c.AMagazzino ? c.Previsto : completata ? c.Prelevato : Math.Max(c.Previsto, c.Prelevato);
            if (quantita <= 0) continue;
            if (c.PesoKg is { } kg) peso += quantita * kg;
            else senzaPeso.Add(c.Descrizione);
        }
        peso = Math.Round(peso, 3, MidpointRounding.AwayFromZero);

        var proposta = RiservaProposta(veicolo.PostiOmologati, veicolo.LunghezzaMm);
        var riserva = riservaCorretta ?? proposta;
        var mancanti = new List<string>();
        if (veicolo.MassaMassimaKg is null) mancanti.Add("massa massima");
        if (veicolo.MassaInOrdineDiMarciaKg is null) mancanti.Add("massa in ordine di marcia");
        // Posti e lunghezza servono solo a proporre la riserva: con quella corretta a mano non mancano.
        if (riserva is null)
        {
            if (veicolo.PostiOmologati is null) mancanti.Add("posti omologati");
            if (veicolo.LunghezzaMm is null) mancanti.Add("lunghezza");
        }
        decimal? residua = veicolo.MassaMassimaKg - veicolo.MassaInOrdineDiMarciaKg - riserva - peso;
        return new(peso, proposta, riserva, residua, senzaPeso, mancanti);
    }

    /// <summary>(posti − 1) × 75 + posti × 10 + metri × 10: il conducente è già nella massa in ordine di marcia.</summary>
    public static int? RiservaProposta(short? posti, int? lunghezzaMm)
        => posti is { } p && lunghezzaMm is { } mm
            ? (p - 1) * 75 + p * 10 + (int)Math.Round(mm / 100m, 0, MidpointRounding.AwayFromZero)
            : null;
}
