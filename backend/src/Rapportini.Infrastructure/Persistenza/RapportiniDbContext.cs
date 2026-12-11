using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;

namespace Rapportini.Infrastructure.Persistenza;

public class RapportiniDbContext(
    DbContextOptions<RapportiniDbContext> options,
    IAziendaCorrente aziendaCorrente,
    TimeProvider? clock = null) : DbContext(options)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public DbSet<Utente> Utenti => Set<Utente>();
    public DbSet<Azienda> Aziende => Set<Azienda>();
    public DbSet<Dipendente> Dipendenti => Set<Dipendente>();
    public DbSet<TipoAttivita> TipiAttivita => Set<TipoAttivita>();
    public DbSet<Attrezzatura> Attrezzature => Set<Attrezzatura>();
    public DbSet<Mezzo> Mezzi => Set<Mezzo>();
    public DbSet<UnitaMisura> UnitaMisura => Set<UnitaMisura>();
    public DbSet<Cliente> Clienti => Set<Cliente>();
    public DbSet<IndirizzoCliente> IndirizziClienti => Set<IndirizzoCliente>();
    public DbSet<Intervento> Interventi => Set<Intervento>();
    public DbSet<RigaAttivita> RigheAttivita => Set<RigaAttivita>();
    public DbSet<UtilizzoAttrezzatura> UtilizziAttrezzature => Set<UtilizzoAttrezzatura>();
    public DbSet<PeriodoMensile> PeriodiMensili => Set<PeriodoMensile>();
    public DbSet<RegistroPeriodo> RegistriPeriodi => Set<RegistroPeriodo>();
    public DbSet<ReportClienteMese> ReportClientiMese => Set<ReportClienteMese>();
    public DbSet<ContrattoCanone> ContrattiCanone => Set<ContrattoCanone>();
    public DbSet<ContrattoCanoneAttivita> ContrattiCanoneAttivita => Set<ContrattoCanoneAttivita>();
    public DbSet<PropostaIntervento> ProposteInterventi => Set<PropostaIntervento>();
    public DbSet<Assenza> Assenze => Set<Assenza>();
    public DbSet<DispositivoNotifiche> DispositiviNotifiche => Set<DispositivoNotifiche>();
    public DbSet<LavoroPianificato> LavoriPianificati => Set<LavoroPianificato>();
    public DbSet<AssegnazioneLavoro> LavoriPianificatiDipendenti => Set<AssegnazioneLavoro>();
    public DbSet<AttivitaPrevista> LavoriPianificatiAttivita => Set<AttivitaPrevista>();
    public DbSet<InvitoDipendente> InvitiDipendenti => Set<InvitoDipendente>();
    public DbSet<LogoAzienda> LoghiAzienda => Set<LogoAzienda>();
    public DbSet<LavoroDaFare> LavoriDaFare => Set<LavoroDaFare>();

    /// <summary>Indice UNIQUE sulla chiave client degli interventi: la sua violazione indica un invio ripetuto concorrente.</summary>
    public const string IndiceChiaveClient = "UX_Interventi_ChiaveClient";

    /// <summary>
    /// <c>immutable_unaccent(testo)</c>: unaccent dichiarata IMMUTABLE (creata nella migration Clienti) per poterla
    /// indicizzare. Usata solo nelle query LINQ.
    /// </summary>
    public static string SenzaAccenti(string testo) => throw new NotSupportedException("Solo nelle query EF.");

    /// <summary>Letta dal global query filter (parametrizzata da EF a ogni query).</summary>
    public int AziendaCorrenteId => aziendaCorrente.Id;

    protected override void OnModelCreating(ModelBuilder b)
    {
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
            e.Property(x => x.Attiva).HasDefaultValue(true);
            e.Property(x => x.CostoKmPredefinito).HasPrecision(6, 3).HasDefaultValue(0.400m);
            e.Property(x => x.AliquotaIva).HasPrecision(4, 2).HasDefaultValue(22.00m);
            e.Property(x => x.ArrotondamentoMinuti).HasDefaultValue((short)15);
            e.Property(x => x.ContaAndataRitorno).HasDefaultValue(true);
            e.Property(x => x.OreGiornata).HasPrecision(4, 2).HasDefaultValue(8m);
            e.Property(x => x.ModalitaChiusuraLavori).HasConversion<short>().HasDefaultValue(ModalitaChiusuraLavori.Totale);
            e.Property(x => x.SedeVia).HasMaxLength(150);
            e.Property(x => x.SedeCap).HasMaxLength(5);
            e.Property(x => x.SedeComune).HasMaxLength(80);
            e.Property(x => x.SedeProvincia).HasMaxLength(2);
            e.Property(x => x.SedeLatitudine).HasPrecision(9, 6);
            e.Property(x => x.SedeLongitudine).HasPrecision(9, 6);
            e.Property(x => x.SedeModificataIl).HasColumnType("timestamptz");
            e.Property(x => x.OrarioPromemoria).HasColumnType("time").HasDefaultValue(Azienda.OrarioPromemoriaPredefinito);
            e.Property(x => x.FusoOrario).HasMaxLength(40).IsRequired().HasDefaultValue(Azienda.FusoOrarioPredefinito);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Aziende_ArrotondamentoMinuti", "\"ArrotondamentoMinuti\" IN (5, 10, 15, 30)");
                t.HasCheckConstraint("CK_Aziende_CostoKmPredefinito", "\"CostoKmPredefinito\" >= 0");
                t.HasCheckConstraint("CK_Aziende_AliquotaIva", "\"AliquotaIva\" >= 0");
                t.HasCheckConstraint("CK_Aziende_ModalitaChiusuraLavori", "\"ModalitaChiusuraLavori\" IN (1, 2)");
                t.HasCheckConstraint("CK_Aziende_OreGiornata", "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");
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
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne(x => x.Azienda).WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Utente).WithMany().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Email }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.UtenteId }).IsUnique().HasFilter("\"UtenteId\" IS NOT NULL");
            e.HasIndex(x => x.UtenteId);
            e.Property(x => x.TokenCalendario).HasMaxLength(64);
            e.HasIndex(x => x.TokenCalendario).IsUnique().HasFilter("\"TokenCalendario\" IS NOT NULL");
            e.Property(x => x.CostoOrario).HasPrecision(10, 2);
            e.Property(x => x.CostoInternoOrario).HasPrecision(10, 2);
            // Sentinel 8 (il default): un valore diverso, anche 0, arriva sempre al database (e al suo check).
            e.Property(x => x.OreGiornata).HasPrecision(4, 2).HasDefaultValue(8m).HasSentinel(8m);
            // Sentinel true: un false esplicito in inserimento arriva al database invece del default.
            e.Property(x => x.PromemoriaAttivi).HasDefaultValue(true).HasSentinel(true);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Dipendenti_CostoOrario", "\"CostoOrario\" >= 0");
                t.HasCheckConstraint("CK_Dipendenti_CostoInternoOrario", "\"CostoInternoOrario\" >= 0");
                t.HasCheckConstraint("CK_Dipendenti_OreGiornata", "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");
            });
        });

        // Unicità del nome tra gli attivi: indice su lower("Nome") creato via SQL nella migration Anagrafiche.
        b.Entity<TipoAttivita>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Ordine).HasDefaultValue((short)0);
            e.Property(x => x.TariffaOraria).HasPrecision(10, 2);
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.ToTable(t => t.HasCheckConstraint("CK_TipiAttivita_TariffaOraria", "\"TariffaOraria\" >= 0"));
        });

        // Sigla unica tra le attive (indice su lower("Sigla")) e una sola unità di sistema per azienda: SQL nella
        // migration UnitaMisura.
        b.Entity<UnitaMisura>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Sigla).HasMaxLength(15).IsRequired();
            e.Property(x => x.Descrizione).HasMaxLength(60);
            e.Property(x => x.Ordine).HasDefaultValue((short)0);
            e.Property(x => x.Sistema).HasDefaultValue(false);
            e.Property(x => x.Attivo).HasDefaultValue(true).HasSentinel(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.ToTable("UnitaMisura", t => t.HasCheckConstraint("CK_UnitaMisura_Sistema",
                "NOT \"Sistema\" OR (\"Attivo\" AND \"Sigla\" = 'h')"));
        });

        b.Entity<Attrezzatura>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(80).IsRequired();
            e.Property(x => x.TipoCosto).HasConversion<short>();
            e.Property(x => x.Costo).HasPrecision(10, 2);
            e.Property(x => x.Ordine).HasDefaultValue((short)0);
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            // Il costo orario usa sempre l'unità di sistema: lo garantisce il codice (le tabelle sono diverse).
            e.HasOne(x => x.UnitaMisura).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.UnitaMisuraId }).HasPrincipalKey(u => new { u.AziendaId, u.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Attrezzature_Costo", "\"Costo\" >= 0"));
        });

        b.Entity<Mezzo>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            e.Property(x => x.Targa).HasMaxLength(10);
            e.Property(x => x.CostoKm).HasPrecision(6, 3);
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.ToTable(t => t.HasCheckConstraint("CK_Mezzi_CostoKm", "\"CostoKm\" >= 0"));
        });

        // Ricerca senza accenti: estensioni e indice trigram su immutable_unaccent(lower("Nome")) (SQL nella migration).
        b.HasPostgresExtension("unaccent");
        b.HasPostgresExtension("pg_trgm");
        b.HasDbFunction(typeof(RapportiniDbContext).GetMethod(nameof(SenzaAccenti))!)
            .HasName("immutable_unaccent").HasSchema("public");

        b.Entity<Cliente>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            e.Property(x => x.PartitaIva).HasMaxLength(11);
            e.Property(x => x.CodiceFiscale).HasMaxLength(16);
            e.Property(x => x.CodiceSdi).HasMaxLength(7);
            e.Property(x => x.Pec).HasMaxLength(256);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Telefono).HasMaxLength(30);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.AddebitaTrasferta).HasDefaultValue(true);
            e.Property(x => x.DaVerificare).HasDefaultValue(false);
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Attivo, x.Nome });
            e.HasMany(x => x.Indirizzi).WithOne(i => i.Cliente)
                .HasForeignKey(i => new { i.AziendaId, i.ClienteId })
                .HasPrincipalKey(x => new { x.AziendaId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<IndirizzoCliente>(e =>
        {
            e.ToTable("IndirizziClienti", t =>
            {
                t.HasCheckConstraint("CK_IndirizziClienti_DistanzaKm", "\"DistanzaKm\" >= 0");
                t.HasCheckConstraint("CK_IndirizziClienti_Manuale", "\"StatoDistanza\" <> 3 OR \"DistanzaKm\" IS NOT NULL");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Etichetta).HasMaxLength(60);
            e.Property(x => x.Via).HasMaxLength(150).IsRequired();
            e.Property(x => x.Cap).HasMaxLength(5).IsRequired();
            e.Property(x => x.Comune).HasMaxLength(80).IsRequired();
            e.Property(x => x.Provincia).HasMaxLength(2).IsRequired();
            e.Property(x => x.Latitudine).HasPrecision(9, 6);
            e.Property(x => x.Longitudine).HasPrecision(9, 6);
            e.Property(x => x.DistanzaKm).HasPrecision(8, 1);
            e.Property(x => x.StatoDistanza).HasConversion<short>();
            e.Property(x => x.DistanzaCalcolataIl).HasColumnType("timestamptz");
            e.Property(x => x.NoteAccesso).HasMaxLength(500);
            e.Property(x => x.Predefinito).HasDefaultValue(false);
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.Ignore(x => x.IndirizzoCompleto);
            e.HasIndex(x => x.ClienteId, "IX_IndirizziClienti_ClienteId");
            // Al più un predefinito tra gli attivi di ogni cliente.
            e.HasIndex(x => x.ClienteId, "UX_IndirizziClienti_Predefinito").IsUnique()
                .HasFilter("\"Predefinito\" AND \"Attivo\"");
            // Bersaglio della FK composita degli interventi: indirizzo dello stesso cliente e della stessa azienda.
            e.HasAlternateKey(x => new { x.AziendaId, x.ClienteId, x.Id });
        });

        // Riferimenti con FK composite (AziendaId, XId): un intervento punta solo ad anagrafiche della propria azienda.
        // La FK verso l'indirizzo è ON UPDATE CASCADE (SQL nella migration Interventi): l'unione di clienti sposta gli
        // indirizzi e con loro gli interventi.
        b.Entity<Intervento>(e =>
        {
            e.ToTable("Interventi", t =>
            {
                t.HasCheckConstraint("CK_Interventi_KmManuali", "\"KmManuali\" >= 0");
                t.HasCheckConstraint("CK_Interventi_Importi",
                    "\"ImportoManodopera\" >= 0 AND \"ImportoAttrezzature\" >= 0 AND \"ImportoTrasferta\" >= 0 AND \"ImportoTotale\" >= 0");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.KmManuali).HasPrecision(8, 1);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.KmTrasferta).HasPrecision(8, 1);
            e.Property(x => x.CostoKmApplicato).HasPrecision(6, 3);
            e.Property(x => x.DistanzaMancante).HasDefaultValue(false);
            e.Property(x => x.ImportoManodopera).HasPrecision(12, 2);
            e.Property(x => x.ImportoAttrezzature).HasPrecision(12, 2);
            e.Property(x => x.ImportoTrasferta).HasPrecision(12, 2);
            e.Property(x => x.ImportoTotale).HasPrecision(12, 2);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Dipendente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.IndirizzoCliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId, x.IndirizzoClienteId })
                .HasPrincipalKey(i => new { i.AziendaId, i.ClienteId, i.Id })
                .OnDelete(DeleteBehavior.Restrict);
            // MATCH SIMPLE: con MezzoId NULL il vincolo non si applica.
            e.HasOne(x => x.Mezzo).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.MezzoId }).HasPrincipalKey(m => new { m.AziendaId, m.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Attivita).WithOne().HasForeignKey(r => r.InterventoId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Attrezzature).WithOne().HasForeignKey(u => u.InterventoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.AziendaId, x.DipendenteId, x.Data });
            e.HasIndex(x => new { x.AziendaId, x.Data, x.ClienteId });
            e.HasIndex(x => x.ClienteId);
            e.HasIndex(x => x.ChiaveClient, IndiceChiaveClient).IsUnique().HasFilter("\"ChiaveClient\" IS NOT NULL");
        });

        // Righe figlie: niente AziendaId, si leggono sempre tramite l'intervento (già filtrato). TipoAttivitaId e
        // AttrezzaturaId hanno FK semplici: l'appartenenza all'azienda la garantisce il validatore.
        b.Entity<RigaAttivita>(e =>
        {
            e.ToTable("RigheAttivita", t => t.HasCheckConstraint("CK_RigheAttivita_Minuti", "\"Minuti\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Descrizione).HasMaxLength(200);
            e.Property(x => x.TariffaApplicata).HasPrecision(10, 2);
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne(x => x.TipoAttivita).WithMany().HasForeignKey(x => x.TipoAttivitaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<UtilizzoAttrezzatura>(e =>
        {
            e.ToTable("UtilizziAttrezzature", t => t.HasCheckConstraint("CK_UtilizziAttrezzature_Quantita", "\"Quantita\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Quantita).HasPrecision(10, 2);
            e.Property(x => x.TipoCostoApplicato).HasConversion<short>();
            e.Property(x => x.CostoApplicato).HasPrecision(10, 2);
            e.Property(x => x.Importo).HasPrecision(12, 2);
            e.HasOne(x => x.Attrezzatura).WithMany().HasForeignKey(x => x.AttrezzaturaId).OnDelete(DeleteBehavior.Restrict);
            // La stessa attrezzatura una volta per intervento: le quantità si sommano.
            e.HasIndex(x => new { x.InterventoId, x.AttrezzaturaId }).IsUnique();
        });

        // Periodi: un record per azienda e mese, creato alla prima transizione.
        b.Entity<PeriodoMensile>(e =>
        {
            e.ToTable("PeriodiMensili", t => t.HasCheckConstraint("CK_PeriodiMensili_Mese", "\"Mese\" BETWEEN 1 AND 12"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.ChiusoIl).HasColumnType("timestamptz");
            e.Property(x => x.AnomalieIgnorate).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                    v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>(),
                    new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>>(
                        (a, c) => a!.SequenceEqual(c!), v => v.Aggregate(0, (h, s) => HashCode.Combine(h, s.GetHashCode())),
                        v => v.ToList()));
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ChiusoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasIndex(x => new { x.AziendaId, x.Anno, x.Mese }).IsUnique();
            e.HasMany(x => x.Registro).WithOne().HasForeignKey(r => r.PeriodoMensileId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RegistroPeriodo>(e =>
        {
            e.ToTable("RegistriPeriodi");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.DaStato).HasConversion<short>();
            e.Property(x => x.AStato).HasConversion<short>();
            e.Property(x => x.Motivo).HasMaxLength(500);
            e.Property(x => x.CreatoIl).HasColumnType("timestamptz");
            e.HasOne(x => x.Dipendente).WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PeriodoMensileId);
        });

        // Canoni: contratto mensile per cliente. Il vincolo di non sovrapposizione dei periodi (EXCLUDE con btree_gist) è
        // SQL nella migration Canoni.
        b.HasPostgresExtension("btree_gist");
        b.Entity<ContrattoCanone>(e =>
        {
            e.ToTable("ContrattiCanone", t =>
            {
                t.HasCheckConstraint("CK_ContrattiCanone_Importo", "\"ImportoMensile\" > 0");
                t.HasCheckConstraint("CK_ContrattiCanone_Periodo", "\"Al\" IS NULL OR \"Al\" >= \"Dal\"");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.ImportoMensile).HasPrecision(12, 2);
            e.Property(x => x.ComprendeTrasferte).HasDefaultValue(true);
            e.Property(x => x.ComprendeAttrezzature).HasDefaultValue(false);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.ClienteId, x.Dal });
            e.HasMany(x => x.Attivita).WithOne().HasForeignKey(a => a.ContrattoCanoneId).OnDelete(DeleteBehavior.Cascade);
        });

        // TipoAttivitaId ha una FK semplice: l'appartenenza all'azienda la garantisce il validatore.
        b.Entity<ContrattoCanoneAttivita>(e =>
        {
            e.ToTable("ContrattiCanoneAttivita");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.HasOne(x => x.TipoAttivita).WithMany().HasForeignKey(x => x.TipoAttivitaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ContrattoCanoneId, x.TipoAttivitaId }).IsUnique();
        });

        b.Entity<ReportClienteMese>(e =>
        {
            e.ToTable("ReportClientiMese", t =>
            {
                t.HasCheckConstraint("CK_ReportClientiMese_Importi",
                    "\"ImportoManodopera\" >= 0 AND \"ImportoAttrezzature\" >= 0 AND \"ImportoTrasferta\" >= 0 AND \"Imponibile\" >= 0 AND \"Iva\" >= 0 AND \"Totale\" >= 0 AND \"ImportoCanone\" >= 0 AND \"ImportoExtra\" >= 0");
                t.HasCheckConstraint("CK_ReportClientiMese_Fatturato",
                    "\"StatoFatturazione\" <> 2 OR (\"NumeroFattura\" IS NOT NULL AND \"DataFattura\" IS NOT NULL)");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.ImportoManodopera).HasPrecision(12, 2);
            e.Property(x => x.ImportoAttrezzature).HasPrecision(12, 2);
            e.Property(x => x.ImportoTrasferta).HasPrecision(12, 2);
            e.Property(x => x.Imponibile).HasPrecision(12, 2);
            e.Property(x => x.ImportoCanone).HasPrecision(12, 2).HasDefaultValue(0m);
            e.Property(x => x.ImportoExtra).HasPrecision(12, 2).HasDefaultValue(0m);
            e.Property(x => x.ValoreConsuntivoCompreso).HasPrecision(12, 2);
            e.Property(x => x.CanoneModificato).HasDefaultValue(false);
            e.Property(x => x.AliquotaIva).HasPrecision(4, 2);
            e.Property(x => x.Iva).HasPrecision(12, 2);
            e.Property(x => x.Totale).HasPrecision(12, 2);
            e.Property(x => x.StatoFatturazione).HasConversion<short>();
            e.Property(x => x.NumeroFattura).HasMaxLength(30);
            e.Property(x => x.TotaleFatturato).HasPrecision(12, 2);
            e.Property(x => x.NoteFatturazione).HasMaxLength(500);
            e.Ignore(x => x.TotaleCambiato);
            e.HasOne(x => x.PeriodoMensile).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.PeriodoMensileId }).HasPrincipalKey(p => new { p.AziendaId, p.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Cliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.PeriodoMensileId, x.ClienteId }).IsUnique();
            e.HasOne(x => x.ContrattoCanone).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ContrattoCanoneId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Proposte di squadra: origine e destinatario con FK composite (stessa azienda). L'intervento creato dalla conferma
        // ha una FK semplice ON DELETE SET NULL (una composita annullerebbe anche AziendaId).
        b.Entity<PropostaIntervento>(e =>
        {
            e.ToTable("ProposteInterventi");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Stato).HasConversion<short>();
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.InterventoOrigine).WithMany(i => i.Proposte)
                .HasForeignKey(x => new { x.AziendaId, x.InterventoOrigineId }).HasPrincipalKey(i => new { i.AziendaId, i.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Destinatario).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DestinatarioId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Intervento>().WithMany().HasForeignKey(x => x.InterventoCreatoId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.InterventoOrigineId, x.DestinatarioId }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.DestinatarioId, x.Stato });
            e.HasIndex(x => x.InterventoCreatoId);
        });

        // Assenze: al più una giornata intera per dipendente e giorno; le assenze a ore hanno i minuti.
        b.Entity<Assenza>(e =>
        {
            e.ToTable("Assenze", t =>
            {
                t.HasCheckConstraint("CK_Assenze_Minuti",
                    "(\"GiornataIntera\" AND \"Minuti\" IS NULL) OR (NOT \"GiornataIntera\" AND \"Minuti\" > 0)");
                t.HasCheckConstraint("CK_Assenze_Tipo", "\"Tipo\" BETWEEN 1 AND 6");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Tipo).HasConversion<short>();
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Dipendente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.DipendenteId, x.Data });
            e.HasIndex(x => new { x.DipendenteId, x.Data }, "UX_Assenze_GiornataIntera").IsUnique().HasFilter("\"GiornataIntera\"");
        });

        // Dispositivi per le notifiche push: dell'utente (globali), un token FCM appartiene a un solo utente.
        b.Entity<DispositivoNotifiche>(e =>
        {
            e.ToTable("DispositiviNotifiche");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.TokenFcm).HasMaxLength(512).IsRequired();
            e.Property(x => x.UserAgent).HasMaxLength(200);
            e.Property(x => x.UltimoUsoIl).HasColumnType("timestamptz");
            e.HasOne(x => x.Utente).WithMany().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.TokenFcm).IsUnique();
            e.HasIndex(x => x.UtenteId);
        });

        // Pianificazione: riferimenti con FK composite come per gli interventi; la FK verso l'indirizzo è ON UPDATE
        // CASCADE (SQL nella migration AddPianificazione) per l'unione di clienti.
        b.Entity<LavoroPianificato>(e =>
        {
            e.ToTable("LavoriPianificati", t => t.HasCheckConstraint("CK_LavoriPianificati_Sequenza", "\"Sequenza\" >= 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.OraInizio).HasColumnType("time");
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.Stato).HasConversion<short>();
            e.Property(x => x.Sequenza).HasDefaultValue(0);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.IndirizzoCliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId, x.IndirizzoClienteId })
                .HasPrincipalKey(i => new { i.AziendaId, i.ClienteId, i.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Attivita).WithOne().HasForeignKey(a => a.LavoroPianificatoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.AziendaId, x.Data });
            e.HasIndex(x => new { x.AziendaId, x.ClienteId });
            // MATCH SIMPLE: con LavoroDaFareId NULL il vincolo non si applica.
            e.HasOne(x => x.LavoroDaFare).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.LavoroDaFareId }).HasPrincipalKey(v => new { v.AziendaId, v.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.LavoroDaFareId });
        });

        // Lista lavori: riferimenti con FK composite; come per la pianificazione la FK verso l'indirizzo è ON UPDATE
        // CASCADE (SQL nella migration AddListaLavori) per l'unione di clienti.
        b.Entity<LavoroDaFare>(e =>
        {
            e.ToTable("LavoriDaFare", t =>
            {
                t.HasCheckConstraint("CK_LavoriDaFare_StimaMinuti", "\"StimaMinuti\" > 0");
                t.HasCheckConstraint("CK_LavoriDaFare_ChiusoRiaperta", "NOT (\"Chiuso\" AND \"Riaperta\")");
                t.HasCheckConstraint("CK_LavoriDaFare_Date",
                    "\"EntroIl\" IS NULL OR \"NonPrimaDel\" IS NULL OR \"EntroIl\" >= \"NonPrimaDel\"");
            });
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Descrizione).HasMaxLength(200).IsRequired();
            e.Property(x => x.Note).HasMaxLength(1000);
            e.Property(x => x.Chiuso).HasDefaultValue(false);
            e.Property(x => x.Riaperta).HasDefaultValue(false);
            e.Property(x => x.ChiusoIl).HasColumnType("timestamptz");
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TipoAttivita).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.TipoAttivitaId }).HasPrincipalKey(t => new { t.AziendaId, t.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Cliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId }).HasPrincipalKey(c => new { c.AziendaId, c.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.IndirizzoCliente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.ClienteId, x.IndirizzoClienteId })
                .HasPrincipalKey(i => new { i.AziendaId, i.ClienteId, i.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DipendentePreferito).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendentePreferitoId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.CreatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.AziendaId, x.Chiuso, x.EntroIl });
        });

        // L'intervento che soddisfa l'assegnazione ha una FK semplice ON DELETE SET NULL, come per le proposte.
        b.Entity<AssegnazioneLavoro>(e =>
        {
            e.ToTable("LavoriPianificatiDipendenti");
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Lavoro).WithMany(l => l.Assegnazioni)
                .HasForeignKey(x => new { x.AziendaId, x.LavoroPianificatoId }).HasPrincipalKey(l => new { l.AziendaId, l.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Dipendente).WithMany()
                .HasForeignKey(x => new { x.AziendaId, x.DipendenteId }).HasPrincipalKey(d => new { d.AziendaId, d.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Intervento>().WithMany().HasForeignKey(x => x.InterventoId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.LavoroPianificatoId, x.DipendenteId }).IsUnique();
            e.HasIndex(x => new { x.AziendaId, x.DipendenteId });
            e.HasIndex(x => x.InterventoId).IsUnique().HasFilter("\"InterventoId\" IS NOT NULL");
        });

        // TipoAttivitaId ha una FK semplice: l'appartenenza all'azienda la garantisce il validatore.
        b.Entity<AttivitaPrevista>(e =>
        {
            e.ToTable("LavoriPianificatiAttivita", t => t.HasCheckConstraint("CK_LavoriPianificatiAttivita_Minuti",
                "\"Minuti\" IS NULL OR \"Minuti\" > 0"));
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Descrizione).HasMaxLength(200);
            e.HasOne(x => x.TipoAttivita).WithMany().HasForeignKey(x => x.TipoAttivitaId).OnDelete(DeleteBehavior.Restrict);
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

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Preparazione();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        Preparazione();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void Preparazione()
    {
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
