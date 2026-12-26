using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Infrastructure.Persistenza;

public class AllestimentiDbContext(
    DbContextOptions<AllestimentiDbContext> options,
    IAziendaCorrente aziendaCorrente,
    TimeProvider? clock = null) : DbContext(options)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public DbSet<Utente> Utenti => Set<Utente>();
    public DbSet<Azienda> Aziende => Set<Azienda>();
    public DbSet<Dipendente> Dipendenti => Set<Dipendente>();
    public DbSet<CostoDipendente> CostiDipendenti => Set<CostoDipendente>();
    public DbSet<UnitaMisura> UnitaMisura => Set<UnitaMisura>();
    public DbSet<InvitoDipendente> InvitiDipendenti => Set<InvitoDipendente>();
    public DbSet<LogoAzienda> LoghiAzienda => Set<LogoAzienda>();
    public DbSet<CategoriaArticolo> CategorieArticolo => Set<CategoriaArticolo>();
    public DbSet<AliquotaIva> AliquoteIva => Set<AliquotaIva>();
    public DbSet<CondizionePagamento> CondizioniPagamento => Set<CondizionePagamento>();
    public DbSet<ModalitaPagamento> ModalitaPagamento => Set<ModalitaPagamento>();
    public DbSet<TipoLavorazione> TipiLavorazione => Set<TipoLavorazione>();
    public DbSet<Articolo> Articoli => Set<Articolo>();
    public DbSet<Soggetto> Soggetti => Set<Soggetto>();
    public DbSet<ContattoSoggetto> ContattiSoggetto => Set<ContattoSoggetto>();
    public DbSet<NotaSoggetto> NoteSoggetto => Set<NotaSoggetto>();
    public DbSet<ArticoloFornitore> ArticoliFornitori => Set<ArticoloFornitore>();
    public DbSet<Veicolo> Veicoli => Set<Veicolo>();
    public DbSet<ProprietaVeicolo> ProprietaVeicoli => Set<ProprietaVeicolo>();
    public DbSet<DistintaBase> DistinteBase => Set<DistintaBase>();
    public DbSet<Numeratore> Numeratori => Set<Numeratore>();
    public DbSet<Preventivo> Preventivi => Set<Preventivo>();
    public DbSet<Commessa> Commesse => Set<Commessa>();
    public DbSet<VoceBudget> VociBudget => Set<VoceBudget>();
    public DbSet<FaseCommessa> FasiCommessa => Set<FaseCommessa>();
    public DbSet<RataCommessa> RateCommessa => Set<RataCommessa>();
    public DbSet<FotoCommessa> FotoCommesse => Set<FotoCommessa>();
    public DbSet<ModelloFascicolo> ModelliFascicolo => Set<ModelloFascicolo>();
    public DbSet<Fascicolo> Fascicoli => Set<Fascicolo>();
    public DbSet<VoceFascicolo> VociFascicolo => Set<VoceFascicolo>();
    public DbSet<AllegatoFascicolo> AllegatiFascicolo => Set<AllegatoFascicolo>();
    public DbSet<Fattura> Fatture => Set<Fattura>();
    public DbSet<RigaFattura> RigheFattura => Set<RigaFattura>();
    public DbSet<Scadenza> Scadenze => Set<Scadenza>();
    public DbSet<Pagamento> Pagamenti => Set<Pagamento>();
    public DbSet<CompensoMensile> CompensiMensili => Set<CompensoMensile>();
    public DbSet<FatturaFornitore> FattureFornitore => Set<FatturaFornitore>();
    public DbSet<MovimentoMagazzino> MovimentiMagazzino => Set<MovimentoMagazzino>();
    public DbSet<SaldoMagazzino> SaldiMagazzino => Set<SaldoMagazzino>();
    public DbSet<RegistrazioneOre> RegistrazioniOre => Set<RegistrazioneOre>();
    public DbSet<Assenza> Assenze => Set<Assenza>();
    public DbSet<PeriodoMensile> PeriodiMensili => Set<PeriodoMensile>();
    public DbSet<RegistroPeriodo> RegistriPeriodo => Set<RegistroPeriodo>();
    public DbSet<CostoCommessa> CostiCommessa => Set<CostoCommessa>();
    public DbSet<ConsuntivoCommessa> ConsuntiviCommessa => Set<ConsuntivoCommessa>();
    public DbSet<OrdineFornitore> OrdiniFornitore => Set<OrdineFornitore>();
    public DbSet<ArrivoMerce> ArriviMerce => Set<ArrivoMerce>();

    public DbSet<ListinoVendita> ListiniVendita => Set<ListinoVendita>();
    public DbSet<PrezzoListinoVendita> PrezziListinoVendita => Set<PrezzoListinoVendita>();

    public DbSet<LavoroPianificato> LavoriPianificati => Set<LavoroPianificato>();
    public DbSet<DispositivoNotifiche> DispositiviNotifiche => Set<DispositivoNotifiche>();
    public DbSet<ImpostazioniPosta> ImpostazioniPosta => Set<ImpostazioniPosta>();
    public DbSet<InvioPreventivo> InviiPreventivo => Set<InvioPreventivo>();

    /// <summary>Nome della proprietà ombra xmin di <see cref="DistintaBase"/> ("Versione" è la versione della distinta).</summary>
    public const string Revisione = "Revisione";

    /// <summary>Nome della proprietà ombra xmin di <see cref="Preventivo"/> ("Revisione" è la revisione del documento).</summary>
    public const string Xmin = "Xmin";

    /// <summary>
    /// <c>immutable_unaccent(testo)</c>: unaccent dichiarata IMMUTABLE (creata nella migration Iniziale) per poterla
    /// indicizzare. Usata solo nelle query LINQ.
    /// </summary>
    public static string SenzaAccenti(string testo) => throw new NotSupportedException("Solo nelle query EF.");

    /// <summary>Letta dal global query filter (parametrizzata da EF a ogni query).</summary>
    public int AziendaCorrenteId => aziendaCorrente.Id;

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Ricerca senza accenti: estensione e funzione immutable_unaccent (SQL nella migration Iniziale).
        b.HasPostgresExtension("unaccent");
        b.HasPostgresExtension("pg_trgm");
        b.HasDbFunction(typeof(AllestimentiDbContext).GetMethod(nameof(SenzaAccenti))!)
            .HasName("immutable_unaccent").HasSchema("public");

        b.Entity<Utente>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.FirebaseUid).HasMaxLength(128).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.NomeVisualizzato).HasMaxLength(100);
            e.HasIndex(x => x.FirebaseUid).IsUnique();
        });

        b.Entity<Azienda>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.RagioneSociale).HasMaxLength(120).IsRequired();
            e.Property(x => x.PartitaIva).HasMaxLength(11);
            e.Property(x => x.CodiceFiscale).HasMaxLength(16);
            e.Property(x => x.Attiva).HasDefaultValue(true);
            e.Property(x => x.SedeVia).HasMaxLength(150);
            e.Property(x => x.SedeCap).HasMaxLength(5);
            e.Property(x => x.SedeComune).HasMaxLength(80);
            e.Property(x => x.SedeProvincia).HasMaxLength(2);
            e.Property(x => x.Telefono).HasMaxLength(30);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Pec).HasMaxLength(256);
            e.Property(x => x.Iban).HasMaxLength(34);
            e.Property(x => x.NotePiePagina).HasMaxLength(500);
            e.Property(x => x.ArrotondamentoMinuti).HasDefaultValue((short)15);
            e.Property(x => x.OreGiornata).HasPrecision(4, 2).HasDefaultValue(8m);
            e.Property(x => x.FusoOrario).HasMaxLength(40).IsRequired().HasDefaultValue(Azienda.FusoOrarioPredefinito);
            e.Property(x => x.RegimeFiscale).HasMaxLength(4).IsRequired().HasDefaultValue("RF01");
            e.Property(x => x.ReaUfficio).HasMaxLength(2);
            e.Property(x => x.ReaNumero).HasMaxLength(20);
            e.Property(x => x.CapitaleSociale).HasPrecision(12, 2);
            e.Property(x => x.PrefissoFattura).HasMaxLength(6);

            e.Property(x => x.OrarioPromemoria).HasDefaultValue(Azienda.OrarioPromemoriaPredefinito)
                .HasSentinel(Azienda.OrarioPromemoriaPredefinito);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Aziende_ArrotondamentoMinuti", "\"ArrotondamentoMinuti\" IN (5, 10, 15, 30)");
                t.HasCheckConstraint("CK_Aziende_OreGiornata", "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");

                t.HasCheckConstraint("CK_Aziende_PostiOfficina", "\"PostiOfficina\" IS NULL OR \"PostiOfficina\" > 0");
            });
        });

        b.Entity<Dipendente>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Cognome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired()
                .HasConversion(v => v.ToLowerInvariant(), v => v);
            e.Property(x => x.Ruolo).HasConversion<short>();
            e.Property(x => x.RegistraOre).HasDefaultValue(true);
            e.Property(x => x.PromemoriaAttivi).HasDefaultValue(true).HasSentinel(true);
            e.Property(x => x.TokenCalendario).HasMaxLength(64);
            e.HasIndex(x => x.TokenCalendario).IsUnique().HasFilter("\"TokenCalendario\" IS NOT NULL");
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne(x => x.Azienda).WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Utente).WithMany().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Email }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.UtenteId }).IsUnique().HasFilter("\"UtenteId\" IS NOT NULL");
            e.HasIndex(x => x.UtenteId);
            // Sentinel 8 (il default): un valore diverso, anche 0, arriva sempre al database (e al suo check).
            e.Property(x => x.OreGiornata).HasPrecision(4, 2).HasDefaultValue(8m).HasSentinel(8m);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Rapporto).HasConversion<short>().HasDefaultValue(RapportoPersona.Dipendente)
                .HasSentinel(RapportoPersona.Dipendente);
            // Non unico: un fornitore può mandare più persone.
            e.HasOne(x => x.Soggetto).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.SoggettoId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Dipendenti_OreGiornata", "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");
                t.HasCheckConstraint("CK_Dipendenti_Rapporto", "\"Rapporto\" IN (1, 2)");
                t.HasCheckConstraint("CK_Dipendenti_Collaboratore",
                    "(\"Rapporto\" = 2) = (\"SoggettoId\" IS NOT NULL) AND (\"Rapporto\" = 1 OR \"Ruolo\" = 2)");
            });
        });

        b.Entity<CostoDipendente>(e =>
        {
            e.ToTable("CostiDipendenti", t => t.HasCheckConstraint("CK_CostiDipendenti_CostoOrario", "\"CostoOrario\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.CostoOrario).HasPrecision(12, 4);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DipendenteId, x.Dal }).IsUnique();
        });

        // Sigla unica tra le attive (indice su lower("Sigla")) e una sola unità di sistema per azienda: SQL nella
        // migration Iniziale.
        b.Entity<UnitaMisura>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Sigla).HasMaxLength(15).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(60);
            e.Property(x => x.Ordine).HasDefaultValue((short)0);
            e.Property(x => x.Decimali).HasDefaultValue((short)0);
            e.Property(x => x.Sistema).HasDefaultValue(false);
            e.Property(x => x.Attivo).HasDefaultValue(true).HasSentinel(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.ToTable("UnitaMisura", t =>
            {
                t.HasCheckConstraint("CK_UnitaMisura_Sistema", "NOT \"Sistema\" OR (\"Attivo\" AND \"Sigla\" = 'h')");
                t.HasCheckConstraint("CK_UnitaMisura_Decimali", "\"Decimali\" BETWEEN 0 AND 3");
            });
        });

        // Inviti: al più uno aperto (né usato né revocato) per dipendente; uno scaduto resta aperto finché non si revoca.
        b.Entity<InvitoDipendente>(e =>
        {
            e.ToTable("InvitiDipendenti", t => t.HasCheckConstraint("CK_InvitoDipendente_Uso",
                "(\"UsatoIl\" IS NULL) = (\"UsatoDaUtenteId\" IS NULL)"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Codice).HasMaxLength(InvitoDipendente.LunghezzaCodice).IsRequired();
            e.Property(x => x.ScadeIl).HasColumnType("timestamptz");
            e.Property(x => x.UsatoIl).HasColumnType("timestamptz");
            e.Property(x => x.RevocatoIl).HasColumnType("timestamptz");
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Dipendente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.CreatoDa).WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Utente>().WithMany().HasForeignKey(x => x.UsatoDaUtenteId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.Codice).IsUnique();
            e.HasIndex(x => x.DipendenteId, "UX_InvitiDipendenti_Aperto").IsUnique()
                .HasFilter("\"UsatoIl\" IS NULL AND \"RevocatoIl\" IS NULL");
        });

        // Loghi: al più uno per azienda (indice UNIQUE su AziendaId), eliminato con l'azienda.
        b.Entity<LogoAzienda>(e =>
        {
            e.ToTable("LoghiAzienda", t =>
            {
                t.HasCheckConstraint("CK_LoghiAzienda_Dimensione",
                    $"octet_length(\"Contenuto\") BETWEEN 1 AND {LogoAzienda.DimensioneMassima}");
                t.HasCheckConstraint("CK_LoghiAzienda_Tipo", "\"TipoContenuto\" IN ('image/png', 'image/jpeg', 'image/webp')");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Contenuto).IsRequired();
            e.Property(x => x.TipoContenuto).HasMaxLength(20).IsRequired();
            e.Property(x => x.Versione).HasMaxLength(32).IsRequired();
            e.HasOne<Azienda>().WithOne().HasForeignKey<LogoAzienda>(x => x.AziendaId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
        });

        // Nomi e codici unici senza distinguere le maiuscole e indici trigram di ricerca: SQL nella migration Articoli.
        b.Entity<CategoriaArticolo>(e =>
        {
            e.ToTable("CategorieArticolo", t =>
            {
                t.HasCheckConstraint("CK_CategorieArticolo_Prefisso", $"\"Prefisso\" ~ '{CodiceArticolo.Formato}'");
                t.HasCheckConstraint("CK_CategorieArticolo_UltimoNumero",
                    $"\"UltimoNumero\" BETWEEN 0 AND {CodiceArticolo.MassimoNumero}");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Prefisso).HasMaxLength(CodiceArticolo.LunghezzaPrefisso).IsRequired();
            e.Property(x => x.UltimoNumero).HasDefaultValue(0L);
            e.HasIndex(x => new { x.AziendaId, x.Prefisso }, "UX_CategorieArticolo_Prefisso").IsUnique();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<CategoriaArticolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CategoriaPadreId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AliquotaIva>(e =>
        {
            e.ToTable("AliquoteIva", t =>
            {
                t.HasCheckConstraint("CK_AliquoteIva_Natura", "(\"Natura\" IS NOT NULL) = (\"Percentuale\" = 0)");
                t.HasCheckConstraint("CK_AliquoteIva_Percentuale", "\"Percentuale\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_AliquoteIva_Predefinita", "NOT \"Predefinita\" OR \"Attivo\"");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Codice).HasMaxLength(10).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(60).IsRequired();
            e.Property(x => x.Percentuale).HasPrecision(5, 2);
            e.Property(x => x.Natura).HasMaxLength(4);
            e.Property(x => x.RiferimentoNormativo).HasMaxLength(100);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => x.AziendaId, "UX_AliquoteIva_Predefinita").IsUnique().HasFilter("\"Predefinita\"");
        });

        b.Entity<TipoLavorazione>(e =>
        {
            e.ToTable("TipiLavorazione", t => t.HasCheckConstraint("CK_TipiLavorazione_Importi",
                "\"TariffaOraria\" >= 0 AND \"CostoOrarioStandard\" >= 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.TariffaOraria).HasPrecision(12, 2);
            e.Property(x => x.CostoOrarioStandard).HasPrecision(12, 4);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<AliquotaIva>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.AliquotaIvaId }).HasPrincipalKey(a => new { a.AziendaId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Articolo>(e =>
        {
            e.ToTable("Articoli", t =>
            {
                t.HasCheckConstraint("CK_Articoli_Importi", "\"PrezzoListino\" >= 0 AND (\"Costo\" IS NULL OR \"Costo\" >= 0)");
                t.HasCheckConstraint("CK_Articoli_Magazzino", "NOT \"GestitoAMagazzino\" OR \"Tipo\" = 1");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Codice).HasMaxLength(30).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(200).IsRequired();
            e.Property(x => x.DescrizioneEstesa).HasMaxLength(2000);
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.PrezzoListino).HasPrecision(12, 2);
            e.Property(x => x.Costo).HasPrecision(12, 4);
            e.Property(x => x.PesoKg).HasPrecision(10, 3);
            e.Property(x => x.CodiceBarre).HasMaxLength(30);
            e.Property(x => x.ScortaMinima).HasPrecision(10, 3);
            // Concorrenza ottimistica su xmin: l'aggiornamento del listino non sovrascrive modifiche contemporanee.
            e.Property<uint>("Versione").IsRowVersion();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<CategoriaArticolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CategoriaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<UnitaMisura>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.UnitaMisuraId }).HasPrincipalKey(u => new { u.AziendaId, u.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AliquotaIva>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.AliquotaIvaId }).HasPrincipalKey(a => new { a.AziendaId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Indici trigram di ricerca: SQL nella migration Soggetti.
        b.Entity<Soggetto>(e =>
        {
            e.ToTable("Soggetti", t => t.HasCheckConstraint("CK_Soggetti_Ruolo",
                "\"Fornitore\" OR \"StatoCliente\" IS NOT NULL"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Forma).HasConversion<short>();
            e.Property(x => x.StatoCliente).HasConversion<short?>();
            e.Property(x => x.Denominazione).HasMaxLength(120);
            e.Property(x => x.Nome).HasMaxLength(60);
            e.Property(x => x.Cognome).HasMaxLength(60);
            e.Property(x => x.NomeCompleto).HasMaxLength(121).HasComputedColumnSql(
                "coalesce(\"Denominazione\", btrim(coalesce(\"Cognome\", '') || ' ' || coalesce(\"Nome\", '')))", stored: true);
            e.Property(x => x.PartitaIva).HasMaxLength(28);
            e.Property(x => x.IdPaese).HasMaxLength(2).IsFixedLength().IsRequired();
            e.Property(x => x.CodiceFiscale).HasMaxLength(16);
            e.Property(x => x.CodiceSdi).HasMaxLength(7);
            e.Property(x => x.Pec).HasMaxLength(256);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Telefono).HasMaxLength(30);
            e.Property(x => x.TelefonoCifre).HasMaxLength(10).HasComputedColumnSql(
                "right(regexp_replace(coalesce(\"Telefono\", ''), '[^0-9]', '', 'g'), 10)", stored: true);
            e.Property(x => x.Via).HasMaxLength(150);
            e.Property(x => x.Cap).HasMaxLength(10);
            e.Property(x => x.Comune).HasMaxLength(80);
            e.Property(x => x.Provincia).HasMaxLength(2);
            e.Property(x => x.ConsegnaVia).HasMaxLength(150);
            e.Property(x => x.ConsegnaCap).HasMaxLength(10);
            e.Property(x => x.ConsegnaComune).HasMaxLength(80);
            e.Property(x => x.ConsegnaProvincia).HasMaxLength(2);
            e.Property(x => x.Origine).HasMaxLength(60);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.IdPaese, x.PartitaIva }).IsUnique()
                .HasFilter("\"PartitaIva\" IS NOT NULL");
            e.HasIndex(x => new { x.AziendaId, x.CodiceFiscale }).IsUnique().HasFilter("\"CodiceFiscale\" IS NOT NULL");
            e.HasIndex(x => new { x.AziendaId, x.ProssimoContatto }).HasFilter("\"ProssimoContatto\" IS NOT NULL");
        });

        // Contatti e diario: righe figlie, l'azienda è quella del soggetto.
        b.Entity<ContattoSoggetto>(e =>
        {
            e.ToTable("ContattiSoggetto");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            e.Property(x => x.Ruolo).HasMaxLength(60);
            e.Property(x => x.Telefono).HasMaxLength(30);
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasOne<Soggetto>().WithMany().HasForeignKey(x => x.SoggettoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.SoggettoId, "IX_ContattiSoggetto_SoggettoId");
            e.HasIndex(x => x.SoggettoId, "UX_ContattiSoggetto_Principale").IsUnique().HasFilter("\"Principale\"");
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<NotaSoggetto>(e =>
        {
            e.ToTable("NoteSoggetto");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Data).HasColumnType("timestamptz");
            e.Property(x => x.Testo).HasMaxLength(2000).IsRequired();
            e.HasOne<Soggetto>().WithMany().HasForeignKey(x => x.SoggettoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.SoggettoId, x.Data });
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ArticoloFornitore>(e =>
        {
            e.ToTable("ArticoliFornitori", t => t.HasCheckConstraint("CK_ArticoliFornitori_Valori",
                "\"Prezzo\" >= 0 AND (\"GiorniConsegna\" IS NULL OR \"GiorniConsegna\" >= 0)"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.CodiceFornitore).HasMaxLength(40);
            e.Property(x => x.Prezzo).HasPrecision(12, 4);
            e.HasOne<Articolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ArticoloId }).HasPrincipalKey(a => new { a.AziendaId, a.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.SoggettoId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ArticoloId, x.SoggettoId }).IsUnique();
            e.HasIndex(x => x.ArticoloId, "UX_ArticoliFornitori_Preferito").IsUnique().HasFilter("\"Preferito\"");
        });

        b.Entity<Veicolo>(e =>
        {
            e.ToTable("Veicoli", t =>
            {
                // Il valore 2 (dell'azienda) è ammesso qui ma non dal validatore: attivarlo non richiederà migrazioni.
                t.HasCheckConstraint("CK_Veicoli_Proprietario", "(\"Proprieta\" = 1) = (\"ProprietarioId\" IS NOT NULL)");
                t.HasCheckConstraint("CK_Veicoli_Identificativo", "\"Targa\" IS NOT NULL OR \"Telaio\" IS NOT NULL");
                t.HasCheckConstraint("CK_Veicoli_Masse", "\"MassaInOrdineDiMarciaKg\" < \"MassaMassimaKg\"");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Targa).HasMaxLength(12);
            e.Property(x => x.Telaio).HasMaxLength(17);
            e.Property(x => x.Marca).HasMaxLength(60).IsRequired();
            e.Property(x => x.Modello).HasMaxLength(60).IsRequired();
            e.Property(x => x.Versione).HasMaxLength(60);
            e.Property(x => x.PrimaImmatricolazione).HasColumnType("date");
            e.Property(x => x.Proprieta).HasConversion<short>().HasDefaultValue(Proprieta.Cliente)
                .HasSentinel(Proprieta.Cliente);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ProprietarioId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Targa }).IsUnique().HasFilter("\"Attivo\" AND \"Targa\" IS NOT NULL");
            e.HasIndex(x => new { x.AziendaId, x.Telaio }).IsUnique();
        });

        b.Entity<ProprietaVeicolo>(e =>
        {
            e.ToTable("ProprietaVeicoli", t => t.HasCheckConstraint("CK_ProprietaVeicoli_Periodo", "\"Al\" >= \"Dal\""));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.HasOne<Veicolo>().WithMany().HasForeignKey(x => x.VeicoloId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Soggetto>().WithMany().HasForeignKey(x => x.SoggettoId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.VeicoloId, "IX_ProprietaVeicoli_VeicoloId");
            e.HasIndex(x => x.VeicoloId, "UX_ProprietaVeicoli_Aperta").IsUnique().HasFilter("\"Al\" IS NULL");
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<DistintaBase>(e =>
        {
            e.ToTable("DistinteBase", t => t.HasCheckConstraint("CK_DistinteBase_Stato", "\"Stato\" IN (1, 2, 3)"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.AttivataIl).HasColumnType("timestamptz");
            e.Property<uint>(Revisione).IsRowVersion();
            e.HasOne<Articolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ArticoloId }).HasPrincipalKey(a => new { a.AziendaId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ArticoloId, x.Versione }).IsUnique();
            e.HasIndex(x => x.ArticoloId, "UX_DistinteBase_Attiva").IsUnique().HasFilter("\"Stato\" = 2");
            e.HasIndex(x => x.ArticoloId, "UX_DistinteBase_Bozza").IsUnique().HasFilter("\"Stato\" = 1");
        });

        // Righe e fasi: figlie, l'azienda è quella della distinta.
        b.Entity<RigaDistinta>(e =>
        {
            e.ToTable("RigheDistinta", t => t.HasCheckConstraint("CK_RigheDistinta_Valori",
                "\"Quantita\" > 0 AND \"ScartoPercento\" BETWEEN 0 AND 100"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Quantita).HasPrecision(10, 3);
            e.Property(x => x.ScartoPercento).HasPrecision(5, 2);
            e.Property(x => x.Note).HasMaxLength(200);
            e.HasOne<DistintaBase>().WithMany(d => d.Righe).HasForeignKey(x => x.DistintaBaseId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Articolo>().WithMany().HasForeignKey(x => x.ArticoloId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FaseDistinta>(e =>
        {
            e.ToTable("FasiDistinta", t => t.HasCheckConstraint("CK_FasiDistinta_Minuti", "\"Minuti\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Descrizione).HasMaxLength(200);
            e.HasOne<DistintaBase>().WithMany(d => d.Fasi).HasForeignKey(x => x.DistintaBaseId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<TipoLavorazione>().WithMany().HasForeignKey(x => x.TipoLavorazioneId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Numeratore>(e =>
        {
            e.ToTable("Numeratori");
            e.HasKey(x => new { x.AziendaId, x.TipoDocumento, x.Anno });
            e.Property(x => x.TipoDocumento).HasConversion<short>();
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Preventivo>(e =>
        {
            e.ToTable("Preventivi", t =>
            {
                t.HasCheckConstraint("CK_Preventivi_Stato", "\"Stato\" IN (1, 2, 3, 4, 5)");
                t.HasCheckConstraint("CK_Preventivi_Sconto", "\"ScontoPercento\" BETWEEN 0 AND 100");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.Oggetto).HasMaxLength(200).IsRequired();
            e.Property(x => x.ScontoPercento).HasPrecision(5, 2);
            e.Property(x => x.CondizioniPagamento).HasMaxLength(2000);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.NoteInterne).HasMaxLength(2000);
            e.Property(x => x.Imponibile).HasPrecision(12, 2);
            e.Property(x => x.Iva).HasPrecision(12, 2);
            e.Property(x => x.Totale).HasPrecision(12, 2);
            e.Property(x => x.CostoTotale).HasPrecision(12, 2);
            e.Property(x => x.InviatoIl).HasColumnType("timestamptz");
            e.Property(x => x.MotivoRifiuto).HasMaxLength(500);
            e.Property(x => x.ChiavePdf).HasMaxLength(200);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.SoggettoId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Veicolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.VeicoloId }).HasPrincipalKey(v => new { v.AziendaId, v.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Numero, x.Revisione }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.Stato, x.ValidoFino });
        });

        // Sezioni e righe: figlie, l'azienda è quella del preventivo.
        b.Entity<SezionePreventivo>(e =>
        {
            e.ToTable("SezioniPreventivo");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Titolo).HasMaxLength(200);
            e.HasOne<Preventivo>().WithMany(p => p.Sezioni).HasForeignKey(x => x.PreventivoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RigaPreventivo>(e =>
        {
            e.ToTable("RighePreventivo", t => t.HasCheckConstraint("CK_RighePreventivo_Valori",
                "\"PrezzoUnitario\" >= 0 AND \"ScontoPercento\" BETWEEN 0 AND 100"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(2000).IsRequired();
            e.Property(x => x.UnitaMisura).HasMaxLength(15);
            e.Property(x => x.Quantita).HasPrecision(10, 3);
            e.Property(x => x.PrezzoUnitario).HasPrecision(12, 2);
            e.Property(x => x.CostoUnitario).HasPrecision(12, 4);
            e.Property(x => x.ScontoPercento).HasPrecision(5, 2);
            e.Property(x => x.PercentualeIva).HasPrecision(5, 2);
            e.Property(x => x.NaturaIva).HasMaxLength(4);
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne<SezionePreventivo>().WithMany(s => s.Righe).HasForeignKey(x => x.SezioneId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Articolo>().WithMany().HasForeignKey(x => x.ArticoloId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DistintaBase>().WithMany().HasForeignKey(x => x.DistintaBaseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoLavorazione>().WithMany().HasForeignKey(x => x.TipoLavorazioneId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AliquotaIva>().WithMany().HasForeignKey(x => x.AliquotaIvaId).OnDelete(DeleteBehavior.Restrict);
        });

        // Commessa: budget, fasi e acconti sono figli, l'azienda è quella della commessa.
        b.Entity<Commessa>(e =>
        {
            e.ToTable("Commesse", t =>
            {
                t.HasCheckConstraint("CK_Commesse_Tipo", "\"Tipo\" IN (1, 2)");
                t.HasCheckConstraint("CK_Commesse_Stato", "\"Stato\" IN (1, 2, 3, 4, 5, 6)");
                t.HasCheckConstraint("CK_Commesse_Allestimento", "\"Tipo\" <> 1 OR \"PreventivoId\" IS NOT NULL");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.Titolo).HasMaxLength(200).IsRequired();
            e.Property(x => x.NoteInterne).HasMaxLength(2000);
            e.Property(x => x.NoteOfficina).HasMaxLength(2000);
            e.Property(x => x.MotivoAnnullo).HasMaxLength(500);
            e.Property(x => x.CostoPreventivato).HasPrecision(12, 2);
            e.Property(x => x.RicavoPrevisto).HasPrecision(12, 2);
            e.Property(x => x.ChiaveConferma).HasMaxLength(200);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.SoggettoId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Veicolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.VeicoloId }).HasPrincipalKey(v => new { v.AziendaId, v.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Preventivo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.PreventivoId }).HasPrincipalKey(p => new { p.AziendaId, p.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Numero }).IsUnique();
            // Un preventivo apre una sola commessa, salvo che sia stata annullata.
            e.HasIndex(x => new { x.AziendaId, x.PreventivoId }, "UX_Commesse_Preventivo").IsUnique()
                .HasFilter("\"PreventivoId\" IS NOT NULL AND \"Stato\" <> 6");
            e.HasIndex(x => new { x.AziendaId, x.Stato });
            e.HasIndex(x => x.SoggettoId);
            e.HasIndex(x => x.VeicoloId);
        });

        b.Entity<VoceBudget>(e =>
        {
            e.ToTable("VociBudget");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(2000).IsRequired();
            e.Property(x => x.UnitaMisura).HasMaxLength(15);
            e.Property(x => x.Quantita).HasPrecision(12, 3);
            e.Property(x => x.CostoUnitario).HasPrecision(12, 4);
            e.Property(x => x.Costo).HasPrecision(12, 2);
            e.HasOne<Commessa>().WithMany(c => c.Voci).HasForeignKey(x => x.CommessaId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Preventivo>().WithMany().HasForeignKey(x => x.PreventivoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Articolo>().WithMany().HasForeignKey(x => x.ArticoloId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoLavorazione>().WithMany().HasForeignKey(x => x.TipoLavorazioneId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CommessaId);
        });

        b.Entity<FaseCommessa>(e =>
        {
            e.ToTable("FasiCommessa", t =>
            {
                t.HasCheckConstraint("CK_FasiCommessa_Stato", "\"Stato\" IN (1, 2, 3)");
                t.HasCheckConstraint("CK_FasiCommessa_Minuti", "\"MinutiPrevisti\" >= 0");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(200).IsRequired();
            e.Property(x => x.FattaIl).HasColumnType("timestamptz");
            e.HasOne<Commessa>().WithMany(c => c.Fasi).HasForeignKey(x => x.CommessaId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<TipoLavorazione>().WithMany().HasForeignKey(x => x.TipoLavorazioneId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.FattaDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendentePreferitoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FaseCommessa>().WithMany().HasForeignKey(x => x.DopoFaseId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.CommessaId);
        });

        b.Entity<RataCommessa>(e =>
        {
            e.ToTable("RateCommessa", t =>
            {
                t.HasCheckConstraint("CK_RateCommessa_Valori",
                    "\"Importo\" >= 0 AND (\"Percentuale\" IS NULL OR \"Percentuale\" BETWEEN 0 AND 100)");
                t.HasCheckConstraint("CK_RateCommessa_Evento", "\"Evento\" IN (1, 2, 3)");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Evento).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(100).IsRequired();
            e.Property(x => x.Percentuale).HasPrecision(5, 2);
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne<Commessa>().WithMany(c => c.Rate).HasForeignKey(x => x.CommessaId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.CommessaId);
        });

        b.Entity<FotoCommessa>(e =>
        {
            e.ToTable("FotoCommesse", t =>
            {
                t.HasCheckConstraint("CK_FotoCommesse_Momento", "\"Momento\" IN (1, 2, 3, 4)");
                t.HasCheckConstraint("CK_FotoCommesse_Byte", "\"Byte\" > 0");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Momento).HasConversion<short>();
            e.Property(x => x.Didascalia).HasMaxLength(200);
            e.Property(x => x.ChiaveFile).HasMaxLength(200).IsRequired();
            e.Property(x => x.ChiaveMiniatura).HasMaxLength(200).IsRequired();
            e.Property(x => x.ScattataIl).HasColumnType("timestamptz");
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<FaseCommessa>().WithMany().HasForeignKey(x => x.FaseId).IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.CommessaId);
        });

        // Fascicolo di collaudo: voci e allegati sono figli, l'azienda è quella del modello o del fascicolo.
        b.Entity<ModelloFascicolo>(e =>
        {
            e.ToTable("ModelliFascicolo");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(500);
            e.Property(x => x.ConfermatoIl).HasColumnType("date");
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Nome }).IsUnique();
        });

        b.Entity<VoceModello>(e =>
        {
            e.ToTable("VociModello");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Titolo).HasMaxLength(150).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(500);
            e.Property(x => x.Riferimento).HasMaxLength(150);
            e.HasOne<ModelloFascicolo>().WithMany(m => m.Voci).HasForeignKey(x => x.ModelloId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ModelloId);
        });

        b.Entity<Fascicolo>(e =>
        {
            e.ToTable("Fascicoli", t =>
            {
                t.HasCheckConstraint("CK_Fascicoli_Esito", "\"Esito\" IS NULL OR \"Esito\" IN (1, 2, 3)");
                t.HasCheckConstraint("CK_Fascicoli_Riserva", "\"RiservaKg\" IS NULL OR \"RiservaKg\" >= 0");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.NomeModello).HasMaxLength(60).IsRequired();
            e.Property(x => x.DataCollaudo).HasColumnType("date");
            e.Property(x => x.Esito).HasConversion<short?>();
            e.Property(x => x.Protocollo).HasMaxLength(60);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ModelloFascicolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ModelloId }).HasPrincipalKey(m => new { m.AziendaId, m.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CommessaId).IsUnique();
        });

        b.Entity<VoceFascicolo>(e =>
        {
            e.ToTable("VociFascicolo", t => t.HasCheckConstraint("CK_VociFascicolo_Stato", "\"Stato\" IN (1, 2, 3, 4)"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Titolo).HasMaxLength(150).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(500);
            e.Property(x => x.Riferimento).HasMaxLength(150);
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.EntroIl).HasColumnType("date");
            e.Property(x => x.Note).HasMaxLength(500);
            e.Ignore(x => x.Manca);
            e.HasOne<Fascicolo>().WithMany(f => f.Voci).HasForeignKey(x => x.FascicoloId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ResponsabileId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.FascicoloId);
        });

        b.Entity<AllegatoFascicolo>(e =>
        {
            e.ToTable("AllegatiFascicolo", t => t.HasCheckConstraint("CK_AllegatiFascicolo_Byte", "\"Byte\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.NomeFile).HasMaxLength(150).IsRequired();
            e.Property(x => x.ChiaveFile).HasMaxLength(200).IsRequired();
            e.Property(x => x.TipoContenuto).HasMaxLength(20).IsRequired();
            e.HasOne<VoceFascicolo>().WithMany(v => v.Allegati).HasForeignKey(x => x.VoceId).OnDelete(DeleteBehavior.Cascade);
            // Eliminata la foto, il collegamento non ha più un file.
            e.HasOne<FotoCommessa>().WithMany().HasForeignKey(x => x.FotoId).IsRequired(false).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.VoceId);
            e.HasIndex(x => new { x.VoceId, x.FotoId }).IsUnique().HasFilter("\"FotoId\" IS NOT NULL");
        });

        // Fatture: numero solo dall'emissione; righe e scadenze seguono la fattura.
        b.Entity<Fattura>(e =>
        {
            e.ToTable("Fatture", t =>
            {
                t.HasCheckConstraint("CK_Fatture_Tipo", "\"Tipo\" IN (1, 2, 3)");
                t.HasCheckConstraint("CK_Fatture_Stato", "\"Stato\" IN (1, 2, 3, 4)");
                t.HasCheckConstraint("CK_Fatture_Numero", "\"Stato\" NOT IN (2, 3) OR \"Numero\" IS NOT NULL");
                t.HasCheckConstraint("CK_Fatture_NotaCredito", "\"Tipo\" <> 3 OR \"FatturaOrigineId\" IS NOT NULL");
                t.HasCheckConstraint("CK_Fatture_Importi", "\"Imponibile\" >= 0 AND \"Iva\" >= 0 AND \"Totale\" >= 0");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.NumeroStampato).HasMaxLength(20);
            e.Property(x => x.DatiCliente).HasColumnType("jsonb");
            e.Property(x => x.Causale).HasMaxLength(200);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.ModalitaPagamento).HasMaxLength(4).IsRequired();
            e.Property(x => x.Imponibile).HasPrecision(12, 2);
            e.Property(x => x.Iva).HasPrecision(12, 2);
            e.Property(x => x.Totale).HasPrecision(12, 2);
            e.Property(x => x.NomeFile).HasMaxLength(50);
            e.Property(x => x.ChiaveXml).HasMaxLength(200);
            e.Property(x => x.ChiavePdf).HasMaxLength(200);
            e.Property(x => x.EmessaIl).HasColumnType("timestamptz");
            e.Property(x => x.MotivoScarto).HasMaxLength(500);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.SoggettoId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Fattura>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.FatturaOrigineId }).HasPrincipalKey(f => new { f.AziendaId, f.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Numero }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.NomeFile }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.Stato, x.Data });
            e.HasIndex(x => x.CommessaId);
        });

        b.Entity<RigaFattura>(e =>
        {
            e.ToTable("RigheFattura", t =>
            {
                t.HasCheckConstraint("CK_RigheFattura_Tipo", "\"Tipo\" IN (1, 2, 3, 4)");
                t.HasCheckConstraint("CK_RigheFattura_Natura", "\"Tipo\" = 4 OR (\"PercentualeIva\" = 0) = (\"NaturaIva\" IS NOT NULL)");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(1000).IsRequired();
            e.Property(x => x.UnitaMisura).HasMaxLength(10);
            e.Property(x => x.Quantita).HasPrecision(10, 3);
            e.Property(x => x.PrezzoUnitario).HasPrecision(12, 2);
            e.Property(x => x.ScontoPercento).HasPrecision(5, 2);
            e.Property(x => x.PercentualeIva).HasPrecision(5, 2);
            e.Property(x => x.NaturaIva).HasMaxLength(4);
            e.Property(x => x.RiferimentoNormativo).HasMaxLength(100);
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne<Fattura>().WithMany(f => f.Righe).HasForeignKey(x => x.FatturaId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Fattura>().WithMany().HasForeignKey(x => x.FatturaAccontoId).IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AliquotaIva>().WithMany().HasForeignKey(x => x.AliquotaIvaId).IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.FatturaId);
            e.HasIndex(x => x.FatturaAccontoId);
        });

        b.Entity<Scadenza>(e =>
        {
            e.ToTable("Scadenze", t =>
            {
                t.HasCheckConstraint("CK_Scadenze_Verso", "\"Verso\" IN (1, 2)");
                t.HasCheckConstraint("CK_Scadenze_Origine", "\"FatturaId\" IS NULL OR \"FatturaFornitoreId\" IS NULL");
            });
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<FatturaFornitore>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.FatturaFornitoreId }).HasPrincipalKey(f => new { f.AziendaId, f.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.FatturaFornitoreId);
            e.HasIndex(x => x.SerieId).HasFilter("\"SerieId\" IS NOT NULL");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Verso).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(200).IsRequired();
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne<Fattura>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.FatturaId }).HasPrincipalKey(f => new { f.AziendaId, f.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.SoggettoId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Verso, x.Data });
            e.HasIndex(x => x.FatturaId);
        });

        // Righe figlie delle scadenze: l'azienda è quella della scadenza. Niente cascata: una scadenza pagata non si elimina.
        b.Entity<Pagamento>(e =>
        {
            e.ToTable("Pagamenti", t =>
            {
                t.HasCheckConstraint("CK_Pagamenti_Importo", "\"Importo\" <> 0");
                t.HasCheckConstraint("CK_Pagamenti_Metodo", "\"Metodo\" IN (1, 2, 3, 4)");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.Property(x => x.Metodo).HasConversion<short>();
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Scadenza>().WithMany().HasForeignKey(x => x.ScadenzaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ScadenzaId);
            e.HasIndex(x => x.CompensazioneId).HasFilter("\"CompensazioneId\" IS NOT NULL");
            e.HasIndex(x => x.Data);
        });

        b.Entity<FatturaFornitore>(e =>
        {
            e.ToTable("FattureFornitore");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.TipoDocumento).HasMaxLength(4).IsRequired();
            e.Property(x => x.Numero).HasMaxLength(FatturaFornitore.LunghezzaNumero).IsRequired();
            e.Property(x => x.Imponibile).HasPrecision(12, 2);
            e.Property(x => x.Iva).HasPrecision(12, 2);
            e.Property(x => x.Totale).HasPrecision(12, 2);
            e.Property(x => x.ChiaveXml).HasMaxLength(200);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.FornitoreId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OrdineFornitore>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.OrdineId }).HasPrincipalKey(o => new { o.AziendaId, o.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.FornitoreId, x.Numero, x.Data }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.Data });
        });

        // Stipendi: un compenso per dipendente, mese e tipo. L'ordine costo ≥ lordo ≥ netto non vale per gli altri importi.
        b.Entity<CompensoMensile>(e =>
        {
            e.ToTable("CompensiMensili", t =>
            {
                t.HasCheckConstraint("CK_CompensiMensili_Mese", "\"Mese\" BETWEEN 1 AND 12");
                t.HasCheckConstraint("CK_CompensiMensili_Tipo", "\"Tipo\" IN (1, 2, 3, 4)");
                t.HasCheckConstraint("CK_CompensiMensili_Importi", "\"Tipo\" = 4 OR "
                    + "((\"Lordo\" IS NULL OR \"Lordo\" >= \"Netto\") AND "
                    + "(\"CostoAzienda\" IS NULL OR \"CostoAzienda\" >= COALESCE(\"Lordo\", \"Netto\")))");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Netto).HasPrecision(12, 2);
            e.Property(x => x.Lordo).HasPrecision(12, 2);
            e.Property(x => x.CostoAzienda).HasPrecision(12, 2);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Dipendente>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DipendenteId, x.Anno, x.Mese, x.Tipo }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Mese });
        });

        foreach (var clr in new[]
        {
            typeof(CategoriaArticolo), typeof(AliquotaIva), typeof(TipoLavorazione), typeof(Articolo), typeof(Soggetto),
            typeof(ArticoloFornitore), typeof(Veicolo), typeof(DistintaBase), typeof(Preventivo), typeof(Commessa), typeof(FotoCommessa), typeof(Fattura),
            typeof(MovimentoMagazzino), typeof(CostoCommessa), typeof(OrdineFornitore), typeof(ArrivoMerce),
            typeof(Scadenza), typeof(FatturaFornitore), typeof(CompensoMensile), typeof(ModelloFascicolo), typeof(Fascicolo),
            typeof(CondizionePagamento), typeof(ModalitaPagamento),
        })
        {
            b.Entity(clr).HasOne(typeof(Azienda)).WithMany().HasForeignKey(nameof(IDiAzienda.AziendaId))
                .OnDelete(DeleteBehavior.Restrict);
            b.Entity(clr).HasOne(typeof(Dipendente)).WithMany().HasForeignKey(nameof(IConAutore.CreatoDaId))
                .OnDelete(DeleteBehavior.Restrict);
            b.Entity(clr).HasOne(typeof(Dipendente)).WithMany().HasForeignKey(nameof(IConAutore.ModificatoDaId))
                .OnDelete(DeleteBehavior.Restrict);
        }

        // Magazzino: i movimenti si inseriscono soltanto, il saldo è il loro riepilogo.
        b.Entity<MovimentoMagazzino>(e =>
        {
            e.ToTable("MovimentiMagazzino", t =>
            {
                t.HasCheckConstraint("CK_MovimentiMagazzino_Tipo", "\"Tipo\" IN (1, 2, 3, 4, 5)");
                t.HasCheckConstraint("CK_MovimentiMagazzino_Commessa", "\"Tipo\" NOT IN (2, 3) OR \"CommessaId\" IS NOT NULL");
                t.HasCheckConstraint("CK_MovimentiMagazzino_Storno", "(\"Tipo\" = 5) = (\"StornoDiId\" IS NOT NULL)");
                t.HasCheckConstraint("CK_MovimentiMagazzino_Causale", "\"Tipo\" <> 4 OR \"Causale\" IS NOT NULL");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Quantita).HasPrecision(10, 3);
            e.Property(x => x.CostoUnitario).HasPrecision(12, 4);
            e.Property(x => x.Valore).HasPrecision(12, 2);
            e.Property(x => x.CostoMedioDopo).HasPrecision(12, 4);
            e.Property(x => x.GiacenzaDopo).HasPrecision(12, 3);
            e.Property(x => x.Causale).HasMaxLength(200);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Articolo>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ArticoloId }).HasPrincipalKey(a => new { a.AziendaId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MovimentoMagazzino>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.StornoDiId }).HasPrincipalKey(m => new { m.AziendaId, m.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.StornoDiId).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.ChiaveClient }).IsUnique().HasFilter("\"ChiaveClient\" IS NOT NULL");
            e.HasIndex(x => new { x.ArticoloId, x.Data });
            e.HasIndex(x => x.CommessaId);
            e.HasIndex(x => new { x.AziendaId, x.Data });
        });

        b.Entity<SaldoMagazzino>(e =>
        {
            e.ToTable("SaldiMagazzino");
            e.HasKey(x => x.ArticoloId);
            e.Property(x => x.ArticoloId).ValueGeneratedNever();
            e.Property(x => x.Giacenza).HasPrecision(12, 3);
            e.Property(x => x.CostoMedio).HasPrecision(12, 4);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Articolo>().WithOne()
                .HasForeignKey<SaldoMagazzino>(x => new { x.AziendaId, x.ArticoloId })
                .HasPrincipalKey<Articolo>(a => new { a.AziendaId, a.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Ore, assenze e mesi.
        b.Entity<RegistrazioneOre>(e =>
        {
            e.ToTable("RegistrazioniOre", t =>
            {
                t.HasCheckConstraint("CK_RegistrazioniOre_Minuti", "\"Minuti\" > 0");
                t.HasCheckConstraint("CK_RegistrazioniOre_Fase", "\"FaseId\" IS NULL OR \"CommessaId\" IS NOT NULL");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Data).HasColumnType("date");
            e.Property(x => x.Note).HasMaxLength(500);
            e.Property(x => x.CostoOrarioApplicato).HasPrecision(12, 4);
            e.HasOne<Dipendente>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FaseCommessa>().WithMany().HasForeignKey(x => x.FaseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TipoLavorazione>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.TipoLavorazioneId }).HasPrincipalKey(t => new { t.AziendaId, t.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Data });
            e.HasIndex(x => x.CommessaId);
            e.HasIndex(x => new { x.DipendenteId, x.Data });
            e.HasIndex(x => new { x.AziendaId, x.ChiaveClient }).IsUnique().HasFilter("\"ChiaveClient\" IS NOT NULL");
            e.HasOne<LavoroPianificato>().WithMany().HasForeignKey(x => x.LavoroPianificatoId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Pianificazione: una fase tolta porta via i suoi lavori.
        b.Entity<LavoroPianificato>(e =>
        {
            e.ToTable("LavoriPianificati", t => t.HasCheckConstraint("CK_LavoriPianificati_Minuti", "\"Minuti\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Data).HasColumnType("date");
            e.Property(x => x.Note).HasMaxLength(500);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FaseCommessa>().WithMany().HasForeignKey(x => x.FaseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Dipendente>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Data });
            e.HasIndex(x => new { x.DipendenteId, x.Data });
            e.HasIndex(x => x.FaseId);
        });

        b.Entity<DispositivoNotifiche>(e =>
        {
            e.ToTable("DispositiviNotifiche");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.TokenFcm).HasMaxLength(512).IsRequired();
            e.Property(x => x.UserAgent).HasMaxLength(200);
            e.Property(x => x.UltimoUsoIl).HasColumnType("timestamptz");
            e.HasOne<Utente>().WithMany().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.TokenFcm).IsUnique();
            e.HasIndex(x => x.UtenteId);
        });

        b.Entity<Assenza>(e =>
        {
            e.ToTable("Assenze", t =>
            {
                t.HasCheckConstraint("CK_Assenze_Tipo", "\"Tipo\" IN (1, 2, 3, 4, 5)");
                t.HasCheckConstraint("CK_Assenze_Minuti",
                    "(\"GiornataIntera\" AND \"Minuti\" IS NULL) OR (NOT \"GiornataIntera\" AND \"Minuti\" > 0)");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Data).HasColumnType("date");
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasOne<Dipendente>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Data });
            e.HasIndex(x => new { x.DipendenteId, x.Data });
        });

        b.Entity<PeriodoMensile>(e =>
        {
            e.ToTable("PeriodiMensili", t =>
            {
                t.HasCheckConstraint("CK_PeriodiMensili_Stato", "\"Stato\" IN (1, 2, 3)");
                t.HasCheckConstraint("CK_PeriodiMensili_Mese", "\"Mese\" BETWEEN 1 AND 12");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.ChiusoIl).HasColumnType("timestamptz");
            e.Property(x => x.AnomalieIgnorate).HasColumnType("text[]");
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ChiusoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Mese }).IsUnique();
        });

        b.Entity<RegistroPeriodo>(e =>
        {
            e.ToTable("RegistriPeriodo");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.DaStato).HasConversion<short>();
            e.Property(x => x.AStato).HasConversion<short>();
            e.Property(x => x.Motivo).HasMaxLength(500);
            e.Property(x => x.CreatoIl).HasColumnType("timestamptz");
            e.HasOne<PeriodoMensile>().WithMany(p => p.Registro).HasForeignKey(x => x.PeriodoMensileId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PeriodoMensileId);
        });

        // Consuntivo: costi esterni e fotografia alla chiusura, una per commessa.
        b.Entity<CostoCommessa>(e =>
        {
            e.ToTable("CostiCommessa", t =>
            {
                t.HasCheckConstraint("CK_CostiCommessa_Tipo", "\"Tipo\" IN (1, 2, 3)");
                t.HasCheckConstraint("CK_CostiCommessa_Importo", "\"Importo\" > 0");
                t.HasCheckConstraint("CK_CostiCommessa_Collaboratore",
                    "\"CollaboratoreId\" IS NULL OR (\"Tipo\" = 1 AND \"FornitoreId\" IS NOT NULL)");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Descrizione).HasMaxLength(200).IsRequired();
            e.Property(x => x.Data).HasColumnType("date");
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.Property(x => x.Riferimento).HasMaxLength(60);
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.FornitoreId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CollaboratoreId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CommessaId);
            e.HasIndex(x => new { x.AziendaId, x.CollaboratoreId }).HasFilter("\"CollaboratoreId\" IS NOT NULL");
        });

        b.Entity<ConsuntivoCommessa>(e =>
        {
            e.ToTable("ConsuntiviCommessa");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.ChiusoIl).HasColumnType("timestamptz");
            e.Property(x => x.RiapertoIl).HasColumnType("timestamptz");
            e.Property(x => x.Ricavo).HasPrecision(12, 2);
            e.Property(x => x.CostoManodopera).HasPrecision(12, 2);
            e.Property(x => x.CostoManodoperaStandard).HasPrecision(12, 2);
            e.Property(x => x.CostoMateriali).HasPrecision(12, 2);
            e.Property(x => x.CostoAltro).HasPrecision(12, 2);
            e.Property(x => x.Mancanze).HasColumnType("text[]");
            e.Property(x => x.MancanzeStandard).HasColumnType("text[]");
            e.Property(x => x.MotivoRiapertura).HasMaxLength(500);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Commessa>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.CommessaId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ChiusoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.RiapertoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CommessaId).IsUnique();
        });

        // Acquisti: le righe non hanno l'azienda, la ereditano dall'ordine e dall'arrivo.
        b.Entity<OrdineFornitore>(e =>
        {
            e.ToTable("OrdiniFornitore", t => t.HasCheckConstraint("CK_OrdiniFornitore_Stato", "\"Stato\" IN (1, 2, 3, 4)"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.Data).HasColumnType("date");
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.Totale).HasPrecision(12, 2);
            e.Property(x => x.ChiavePdf).HasMaxLength(200);
            e.Property(x => x.InviatoIl).HasColumnType("timestamptz");
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Soggetto>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.FornitoreId }).HasPrincipalKey(s => new { s.AziendaId, s.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Numero }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.Stato, x.ConsegnaPrevista });
            e.HasIndex(x => x.FornitoreId);
        });

        b.Entity<RigaOrdineFornitore>(e =>
        {
            e.ToTable("RigheOrdineFornitore", t => t.HasCheckConstraint("CK_RigheOrdineFornitore_Valori",
                "\"Quantita\" > 0 AND \"PrezzoUnitario\" >= 0 AND \"ScontoPercento\" BETWEEN 0 AND 100"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.CodiceFornitore).HasMaxLength(40);
            e.Property(x => x.Descrizione).HasMaxLength(200).IsRequired();
            e.Property(x => x.UnitaMisura).HasMaxLength(15);
            e.Property(x => x.Quantita).HasPrecision(10, 3);
            e.Property(x => x.PrezzoUnitario).HasPrecision(12, 4);
            e.Property(x => x.ScontoPercento).HasPrecision(5, 2);
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne<OrdineFornitore>().WithMany(o => o.Righe).HasForeignKey(x => x.OrdineId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Articolo>().WithMany().HasForeignKey(x => x.ArticoloId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Commessa>().WithMany().HasForeignKey(x => x.CommessaId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrdineId);
            e.HasIndex(x => x.ArticoloId);
            e.HasIndex(x => x.CommessaId);
        });

        b.Entity<ArrivoMerce>(e =>
        {
            e.ToTable("ArriviMerce");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Data).HasColumnType("date");
            e.Property(x => x.RiferimentoDdt).HasMaxLength(60);
            e.HasOne<OrdineFornitore>().WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.OrdineId }).HasPrincipalKey(o => new { o.AziendaId, o.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrdineId);
        });

        b.Entity<RigaArrivo>(e =>
        {
            e.ToTable("RigheArrivo", t => t.HasCheckConstraint("CK_RigheArrivo_Valori",
                "\"Quantita\" > 0 AND \"CostoUnitario\" >= 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Quantita).HasPrecision(10, 3);
            e.Property(x => x.CostoUnitario).HasPrecision(12, 4);
            e.HasOne<ArrivoMerce>().WithMany(a => a.Righe).HasForeignKey(x => x.ArrivoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<RigaOrdineFornitore>().WithMany().HasForeignKey(x => x.RigaOrdineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MovimentoMagazzino>().WithMany().HasForeignKey(x => x.MovimentoId).IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CostoCommessa>().WithMany().HasForeignKey(x => x.CostoCommessaId).IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ArrivoId);
            e.HasIndex(x => x.RigaOrdineId);
            e.HasIndex(x => x.MovimentoId);
            e.HasIndex(x => x.CostoCommessaId);
        });

        // Listini di vendita: i prezzi sono righe figlie, l'azienda è quella del listino.
        b.Entity<ListinoVendita>(e =>
        {
            e.ToTable("ListiniVendita");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(100).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(500);
            e.Property(x => x.Attivo).HasDefaultValue(true).HasSentinel(true);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Nome }).IsUnique();
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PrezzoListinoVendita>(e =>
        {
            e.ToTable("PrezziListinoVendita", t => t.HasCheckConstraint("CK_PrezziListinoVendita_Prezzo", "\"Prezzo\" >= 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Prezzo).HasPrecision(12, 2);
            e.HasOne<ListinoVendita>().WithMany(l => l.Prezzi).HasForeignKey(x => x.ListinoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Articolo>().WithMany().HasForeignKey(x => x.ArticoloId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ListinoId, x.ArticoloId }).IsUnique();
            e.HasIndex(x => x.ArticoloId);
        });

        ConfiguraPagamenti(b);

        b.Entity<Soggetto>().HasOne<ListinoVendita>().WithMany()
            .HasForeignKey(x => new { x.AziendaId, x.ListinoId }).HasPrincipalKey(l => new { l.AziendaId, l.Id })
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Preventivo>().HasOne<ListinoVendita>().WithMany()
            .HasForeignKey(x => new { x.AziendaId, x.ListinoId }).HasPrincipalKey(l => new { l.AziendaId, l.Id })
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Commessa>().HasOne<ListinoVendita>().WithMany()
            .HasForeignKey(x => new { x.AziendaId, x.ListinoId }).HasPrincipalKey(l => new { l.AziendaId, l.Id })
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Fattura>().HasOne<ListinoVendita>().WithMany()
            .HasForeignKey(x => new { x.AziendaId, x.ListinoId }).HasPrincipalKey(l => new { l.AziendaId, l.Id })
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RigaFattura>().HasOne<Articolo>().WithMany().HasForeignKey(x => x.ArticoloId)
            .IsRequired(false).OnDelete(DeleteBehavior.Restrict);

        // Posta in uscita: al più una per azienda.
        b.Entity<ImpostazioniPosta>(e =>
        {
            e.ToTable("ImpostazioniPosta", t => t.HasCheckConstraint("CK_ImpostazioniPosta_Porta",
                $"\"Porta\" IN ({string.Join(", ", Domain.Entita.ImpostazioniPosta.PorteAmmesse)})"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Provider).HasConversion<short>();
            e.Property(x => x.Server).HasMaxLength(120).IsRequired();
            e.Property(x => x.Utente).HasMaxLength(254).IsRequired();
            e.Property(x => x.PasswordCifrata).IsRequired();
            e.Property(x => x.Mittente).HasMaxLength(254).IsRequired();
            e.Property(x => x.NomeMittente).HasMaxLength(120);
            e.Property(x => x.Ccn).HasMaxLength(254);
            e.HasOne<Azienda>().WithOne().HasForeignKey<ImpostazioniPosta>(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
        });

        // Storico degli invii: riga figlia del preventivo.
        b.Entity<InvioPreventivo>(e =>
        {
            e.ToTable("InviiPreventivo");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Destinatario).HasMaxLength(254).IsRequired();
            e.Property(x => x.Oggetto).HasMaxLength(300).IsRequired();
            e.HasOne<Preventivo>().WithMany().HasForeignKey(x => x.PreventivoId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PreventivoId);
        });

        // Audit: timestamptz su ogni tabella; filtro per azienda su ogni IDiAzienda.
        foreach (var et in b.Model.GetEntityTypes())
        {
            var clr = et.ClrType;
            if (typeof(IConAudit).IsAssignableFrom(clr))
            {
                b.Entity(clr).Property(nameof(IConAudit.CreatoIl)).HasColumnType("timestamptz");
                b.Entity(clr).Property(nameof(IConAudit.ModificatoIl)).HasColumnType("timestamptz");
            }
            if (typeof(IDiAzienda).IsAssignableFrom(clr))
            {
                var p = Expression.Parameter(clr, "e");
                var filtro = Expression.Lambda(
                    Expression.Equal(
                        Expression.Property(p, nameof(IDiAzienda.AziendaId)),
                        Expression.Property(Expression.Constant(this), nameof(AziendaCorrenteId))),
                    p);
                b.Entity(clr).HasQueryFilter(filtro);
            }
        }
    }

    /// <summary>Condizioni e modalità di pagamento, con i riferimenti da soggetti e documenti.</summary>
    private static void ConfiguraPagamenti(ModelBuilder b)
    {
        b.Entity<CondizionePagamento>(e =>
        {
            e.ToTable("CondizioniPagamento", t => t.HasCheckConstraint("CK_CondizioniPagamento_Predefinita",
                "NOT \"Predefinita\" OR \"Attivo\""));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(200);
            e.Property(x => x.Attivo).HasDefaultValue(true).HasSentinel(true);
            e.Property<uint>(Xmin).IsRowVersion();
            e.Ignore(x => x.Testo);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Nome }).IsUnique();
            e.HasIndex(x => x.AziendaId, "UX_CondizioniPagamento_Predefinita").IsUnique().HasFilter("\"Predefinita\"");
        });

        // Rate: righe figlie, l'azienda è quella della condizione.
        b.Entity<RataCondizione>(e =>
        {
            e.ToTable("RateCondizione", t =>
            {
                t.HasCheckConstraint("CK_RateCondizione_Percentuale", "\"Percentuale\" > 0 AND \"Percentuale\" <= 100");
                t.HasCheckConstraint("CK_RateCondizione_Giorni", "\"Giorni\" BETWEEN 0 AND 365");
                t.HasCheckConstraint("CK_RateCondizione_GiorniDopo",
                    "\"GiorniDopo\" BETWEEN 0 AND 31 AND (\"GiorniDopo\" = 0 OR \"FineMese\")");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Percentuale).HasPrecision(5, 2);
            e.Property(x => x.GiorniDopo).HasDefaultValue((short)0);
            e.HasOne<CondizionePagamento>().WithMany(c => c.Rate).HasForeignKey(x => x.CondizioneId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.CondizioneId);
        });

        b.Entity<ModalitaPagamento>(e =>
        {
            e.ToTable("ModalitaPagamento", t =>
            {
                t.HasCheckConstraint("CK_ModalitaPagamento_Codice", "\"Codice\" ~ '^MP(0[1-9]|1[0-9]|2[0-3])$'");
                t.HasCheckConstraint("CK_ModalitaPagamento_Predefinita", "NOT \"Predefinita\" OR \"Attivo\"");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Codice).HasMaxLength(4).IsRequired();
            e.Property(x => x.Attivo).HasDefaultValue(true).HasSentinel(true);
            e.Property<uint>(Xmin).IsRowVersion();
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Nome }).IsUnique();
            e.HasIndex(x => x.AziendaId, "UX_ModalitaPagamento_Predefinita").IsUnique().HasFilter("\"Predefinita\"");
        });

        RiferimentoCondizione<Soggetto>(b, "AziendaId", nameof(Soggetto.CondizioneVenditaId));
        RiferimentoCondizione<Soggetto>(b, "AziendaId", nameof(Soggetto.CondizioneAcquistoId));
        RiferimentoModalita<Soggetto>(b, "AziendaId", nameof(Soggetto.ModalitaVenditaId));
        RiferimentoModalita<Soggetto>(b, "AziendaId", nameof(Soggetto.ModalitaAcquistoId));
        RiferimentoCondizione<Preventivo>(b, "AziendaId", nameof(Preventivo.CondizionePagamentoId));
        RiferimentoModalita<Preventivo>(b, "AziendaId", nameof(Preventivo.ModalitaPagamentoId));
        RiferimentoCondizione<Fattura>(b, "AziendaId", nameof(Fattura.CondizionePagamentoId));
        RiferimentoModalita<Fattura>(b, "AziendaId", nameof(Fattura.ModalitaPagamentoId));

        b.Entity<Preventivo>().Property(x => x.CondizioneDescrizione).HasMaxLength(200);
        b.Entity<Preventivo>().Property(x => x.ModalitaNome).HasMaxLength(60);
        b.Entity<Fattura>().Property(x => x.CondizioneDescrizione).HasMaxLength(200);
        b.Entity<Fattura>().Property(x => x.ModalitaNome).HasMaxLength(60);
    }

    private static void RiferimentoCondizione<T>(ModelBuilder b, string azienda, string colonna) where T : class
        => b.Entity<T>().HasOne<CondizionePagamento>().WithMany().HasForeignKey(azienda, colonna)
            .HasPrincipalKey(x => new { x.AziendaId, x.Id }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);

    private static void RiferimentoModalita<T>(ModelBuilder b, string azienda, string colonna) where T : class
        => b.Entity<T>().HasOne<ModalitaPagamento>().WithMany().HasForeignKey(azienda, colonna)
            .HasPrincipalKey(x => new { x.AziendaId, x.Id }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Preparazione();
        foreach (var riga in RigheNegative())
            if (!ParenteEVariante(riga, Set<Preventivo>().Where(p => p.Sezioni.Any(s => s.Id == riga.SezioneId)).Select(p => p.CommessaId).FirstOrDefault()))
                throw new InvalidOperationException(MessaggioNegativa);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        Preparazione();
        foreach (var riga in RigheNegative())
        {
            var commessaId = await Set<Preventivo>().Where(p => p.Sezioni.Any(s => s.Id == riga.SezioneId))
                .Select(p => p.CommessaId).FirstOrDefaultAsync(ct);
            if (!ParenteEVariante(riga, commessaId)) throw new InvalidOperationException(MessaggioNegativa);
        }
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private const string MessaggioNegativa = "RighePreventivo: una quantità negativa è ammessa solo nelle varianti di una commessa.";

    /// <summary>Le righe nuove o modificate con quantità negativa: solo una variante può averne.</summary>
    private List<RigaPreventivo> RigheNegative() => [.. ChangeTracker.Entries<RigaPreventivo>()
        .Where(e => e.State is EntityState.Added or EntityState.Modified && e.Entity.Quantita < 0).Select(e => e.Entity)];

    /// <summary>Se la sezione della riga è tracciata, il preventivo si legge dal tracker; altrimenti vale il valore letto dal database.</summary>
    private bool ParenteEVariante(RigaPreventivo riga, int? commessaDalDatabase)
    {
        var sezione = ChangeTracker.Entries<SezionePreventivo>().Select(e => e.Entity).FirstOrDefault(s => s.Righe.Contains(riga));
        var preventivo = sezione is null ? null
            : ChangeTracker.Entries<Preventivo>().Select(e => e.Entity).FirstOrDefault(p => p.Id == sezione.PreventivoId && p.Id != 0 || p.Sezioni.Contains(sezione));
        return (preventivo is not null ? preventivo.CommessaId : commessaDalDatabase) is not null;
    }

    private void Preparazione()
    {
        if (ChangeTracker.Entries<MovimentoMagazzino>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("MovimentiMagazzino: un movimento non si modifica né si elimina, si storna.");

        if (ChangeTracker.Entries<InvioPreventivo>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("InviiPreventivo: un invio registrato non si modifica né si elimina.");

        var ora = _clock.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;

            if (entry.Entity is IConAudit audit)
            {
                if (entry.State == EntityState.Added) audit.CreatoIl = ora;
                audit.ModificatoIl = ora;
            }

            if (entry.Entity is IDiAzienda dato)
            {
                if (entry.State == EntityState.Added && dato.AziendaId == 0 && aziendaCorrente.Impostata)
                    dato.AziendaId = aziendaCorrente.Id;

                if (dato.AziendaId == 0)
                    throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}: AziendaId non valorizzato.");
                if (aziendaCorrente.Impostata && dato.AziendaId != aziendaCorrente.Id)
                    throw new InvalidOperationException(
                        $"{entry.Metadata.ClrType.Name}: AziendaId {dato.AziendaId} diverso dall'azienda corrente {aziendaCorrente.Id}.");
            }
        }
    }
}
