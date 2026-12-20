using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Tests.Importazioni;

public class MotoreImportazioneTests
{
    public sealed record DatiProva(int Riga, string? Nome, decimal? Valore);

    /// <summary>Tracciato minimo: nome obbligatorio, valore non negativo, chiave = nome.</summary>
    private sealed class TracciatoProva : ITracciato<DatiProva>
    {
        public string Nome => "prova";
        public string Foglio => "Prova";
        public IReadOnlyList<ColonnaModello> Colonne { get; } =
            [new("Nome", "Nome", Obbligatoria: true), new("Valore", "Valore", Tipo: TipoColonna.Numero)];
        public IReadOnlyList<string> Istruzioni => [];
        public List<ElementoLetto<DatiProva>> Costruisci(IReadOnlyList<RigaLetta> righe) => [];
        public int[] Righe(DatiProva d) => [d.Riga];

        public List<Motivo> Valida(DatiProva d)
        {
            var m = new List<Motivo>();
            if (string.IsNullOrWhiteSpace(d.Nome)) m.Add(new Motivo(d.Riga, "Nome", "Il nome è obbligatorio"));
            if (d.Valore is null) m.Add(new Motivo(d.Riga, "Valore", "Il valore è obbligatorio"));
            if (d.Valore < 0) m.Add(new Motivo(d.Riga, "Valore", "Non può essere negativo"));
            return m;
        }

        public IEnumerable<string> Chiavi(DatiProva d) => d.Nome is { } n ? ["n:" + n.Trim().ToLowerInvariant()] : [];
        public Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct) => throw new NotSupportedException();
        public string Descrizione(DatiProva d) => d.Nome ?? "";
        public Task CreaAsync(IReadOnlyList<DatiProva> elementi, ContestoImportazione c, CancellationToken ct) => throw new NotSupportedException();
    }

    private static readonly TracciatoProva T = new();

    private static ElementoLetto<DatiProva> E(int riga, string? nome, decimal? valore = 1, params Motivo[] lettura)
        => new(new DatiProva(riga, nome, valore), [.. lettura]);

    [Fact]
    public void Valido_errore_e_gia_presente_con_riepilogo()
    {
        var a = MotoreImportazione.Stati(T, [E(2, "Uno"), E(3, null), E(4, " DUE ")], ["n:due"]);

        Assert.Equal([StatoElemento.Valido, StatoElemento.Errore, StatoElemento.GiaPresente], a.Elementi.Select(e => e.Stato));
        Assert.Equal((1, 1, 1), (a.Valide, a.Errori, a.GiaPresenti));
        Assert.Equal(["Riga 3: Il nome è obbligatorio"], a.Elementi[1].Errori);
        Assert.Null(a.Elementi[1].Dati);
        Assert.NotNull(a.Elementi[2].Dati);
    }

    [Fact]
    public void Chiave_ripetuta_nel_file_rende_errore_la_seconda()
    {
        var a = MotoreImportazione.Stati(T, [E(2, "Uno"), E(3, "Due"), E(5, "uno ")], []);
        Assert.Equal(StatoElemento.Valido, a.Elementi[0].Stato);
        Assert.Equal(StatoElemento.Errore, a.Elementi[2].Stato);
        Assert.Equal(["Riga 5: Ripetuto alla riga 2"], a.Elementi[2].Errori);
    }

    [Fact]
    public void Piu_motivi_e_nessun_doppione_per_la_cella_illeggibile()
    {
        // Valore illeggibile (null dalla lettura): il validatore direbbe "obbligatorio" sulla stessa cella.
        var a = MotoreImportazione.Stati(T, [E(7, "", null, new Motivo(7, "Valore", "Valore: non è un numero valido"))], []);
        Assert.Equal(["Riga 7: Il nome è obbligatorio", "Riga 7: Valore: non è un numero valido"], a.Elementi[0].Errori.Order());
    }

    [Fact]
    public void Errore_prevale_su_gia_presente()
    {
        var a = MotoreImportazione.Stati(T, [E(2, "Uno", -1)], ["n:uno"]);
        Assert.Equal(StatoElemento.Errore, Assert.Single(a.Elementi).Stato);
    }
}
