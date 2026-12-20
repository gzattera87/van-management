using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain;

/// <summary>Riga di un preventivo che conta, nei soli campi che servono al budget.</summary>
/// <param name="Quantita">Negativa nelle righe di una variante che tolgono qualcosa.</param>
/// <param name="CostoUnitario">Copiato sulla riga; per la manodopera è il costo orario standard.</param>
public record RigaDaEsplodere(TipoRiga Tipo, int? ArticoloId, int? DistintaBaseId, int? TipoLavorazioneId,
    string Descrizione, string? UnitaMisura, decimal Quantita, decimal? CostoUnitario);

/// <param name="Descrizione">Quella della fase, o il nome della lavorazione se manca.</param>
public record FaseEsplosione(int TipoLavorazioneId, string Descrizione, int Minuti, decimal CostoOrario);

public record DistintaEsplosione(IReadOnlyList<ComponenteDistinta> Componenti, IReadOnlyList<FaseEsplosione> Fasi);

/// <param name="Distinta">La distinta attiva, per gli assiemi che ne hanno una.</param>
public record ArticoloEsplosione(int Id, string Descrizione, string UnitaMisura, TipoArticolo Tipo, decimal? Costo,
    DistintaEsplosione? Distinta = null);

/// <summary>Voce di budget prima di essere salvata.</summary>
public record VoceEsplosa(TipoVoceBudget Tipo, int? ArticoloId, int? TipoLavorazioneId, string Descrizione,
    string? UnitaMisura, decimal Quantita, int Minuti, decimal? CostoUnitario)
{
    /// <summary>Null se manca il costo unitario.</summary>
    public decimal? Costo => CostoUnitario is null ? null
        : Tipo == TipoVoceBudget.Manodopera
            ? EsplosoreBudget.Arrotonda(Minuti * CostoUnitario.Value / 60)
            : EsplosoreBudget.Arrotonda(Quantita * CostoUnitario.Value);
}

/// <summary>Una fase ricavata dalla manodopera di un preventivo: voci con la stessa lavorazione e descrizione.</summary>
public record FaseEsplosa(int? TipoLavorazioneId, string Descrizione, int Minuti);

public record RisultatoEsplosione(IReadOnlyList<VoceEsplosa> Voci, IReadOnlyList<FaseEsplosa> Fasi)
{
    public bool Parziale => Voci.Any(v => v.CostoUnitario is null);
}

/// <summary>Trasforma le righe di un preventivo nel budget di una commessa (design D3 di add-ordini-commesse).</summary>
public static class EsplosoreBudget
{
    public static decimal Arrotonda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    private static decimal Quantita(decimal v) => Math.Round(v, 3, MidpointRounding.AwayFromZero);

    private static int Minuti(decimal v) => (int)Math.Round(v, 0, MidpointRounding.AwayFromZero);

    /// <param name="distinte">Le distinte salvate nelle righe, per id: le quantità sono quelle.</param>
    /// <param name="articoli">Gli articoli con la distinta attiva: le sottodistinte sono quelle di oggi.</param>
    public static RisultatoEsplosione Esplodi(IEnumerable<RigaDaEsplodere> righe,
        IReadOnlyDictionary<int, DistintaEsplosione> distinte, IReadOnlyDictionary<int, ArticoloEsplosione> articoli)
    {
        var voci = new List<VoceEsplosa>();

        void Materiale(ArticoloEsplosione a, decimal quantita, int livello)
        {
            if (a.Distinta is { } sotto && a.Tipo == TipoArticolo.Assieme)
            {
                if (livello > 20) throw new InvalidOperationException($"Ciclo nella distinta dell'articolo {a.Id}");
                Distinta(sotto, quantita, livello + 1);
                return;
            }
            voci.Add(new(a.Tipo == TipoArticolo.Servizio ? TipoVoceBudget.Altro : TipoVoceBudget.Materiale, a.Id, null,
                a.Descrizione, a.UnitaMisura, Quantita(quantita), 0, a.Costo));
        }

        void Distinta(DistintaEsplosione d, decimal moltiplicatore, int livello)
        {
            foreach (var c in d.Componenti)
                Materiale(articoli[c.ArticoloId], moltiplicatore * c.Quantita * (1 + c.ScartoPercento / 100), livello);
            foreach (var f in d.Fasi)
            {
                var minuti = Minuti(moltiplicatore * f.Minuti);
                voci.Add(new(TipoVoceBudget.Manodopera, null, f.TipoLavorazioneId, f.Descrizione, "h",
                    Quantita(minuti / 60m), minuti, f.CostoOrario));
            }
        }

        foreach (var r in righe)
        {
            switch (r.Tipo)
            {
                case TipoRiga.Nota:
                    break;
                case TipoRiga.Manodopera:
                    var minuti = Minuti(r.Quantita * 60);
                    voci.Add(new(TipoVoceBudget.Manodopera, null, r.TipoLavorazioneId, r.Descrizione, "h",
                        Quantita(r.Quantita), minuti, r.CostoUnitario));
                    break;
                case TipoRiga.Articolo when r.ArticoloId is { } id && articoli.TryGetValue(id, out var a):
                    if (a.Tipo == TipoArticolo.Assieme && r.DistintaBaseId is { } d && distinte.TryGetValue(d, out var distinta))
                        Distinta(distinta, r.Quantita, 0);
                    else if (a.Tipo == TipoArticolo.Materiale)
                        voci.Add(new(TipoVoceBudget.Materiale, id, null, r.Descrizione, r.UnitaMisura,
                            Quantita(r.Quantita), 0, r.CostoUnitario));
                    else
                        voci.Add(new(TipoVoceBudget.Altro, id, null, r.Descrizione, r.UnitaMisura,
                            Quantita(r.Quantita), 0, r.CostoUnitario));
                    break;
                default:
                    voci.Add(new(TipoVoceBudget.Altro, r.ArticoloId, null, r.Descrizione, r.UnitaMisura,
                        Quantita(r.Quantita), 0, r.CostoUnitario));
                    break;
            }
        }

        var fasi = voci.Where(v => v.Tipo == TipoVoceBudget.Manodopera)
            .GroupBy(v => (v.TipoLavorazioneId, v.Descrizione))
            .Select(g => new FaseEsplosa(g.Key.TipoLavorazioneId, g.Key.Descrizione, g.Sum(v => v.Minuti)))
            .ToList();
        return new(voci, fasi);
    }
}
