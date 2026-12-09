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
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Aziende_ArrotondamentoMinuti", "\"ArrotondamentoMinuti\" IN (5, 10, 15, 30)");
                t.HasCheckConstraint("CK_Aziende_CostoKmPredefinito", "\"CostoKmPredefinito\" >= 0");
                t.HasCheckConstraint("CK_Aziende_AliquotaIva", "\"AliquotaIva\" >= 0");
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
            e.Property(x => x.CostoOrario).HasPrecision(10, 2);
            e.Property(x => x.CostoInternoOrario).HasPrecision(10, 2);
            e.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ModificatoDaId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Dipendenti_CostoOrario", "\"CostoOrario\" >= 0");
                t.HasCheckConstraint("CK_Dipendenti_CostoInternoOrario", "\"CostoInternoOrario\" >= 0");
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

        b.Entity<Attrezzatura>(e =>
        {
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Nome).HasMaxLength(80).IsRequired();
            e.Property(x => x.TipoCosto).HasConversion<short>();
            e.Property(x => x.Costo).HasPrecision(10, 2);
            e.Property(x => x.UnitaMisura).HasMaxLength(15).IsRequired();
            e.Property(x => x.Ordine).HasDefaultValue((short)0);
            e.Property(x => x.Attivo).HasDefaultValue(true);
            e.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
            e.HasAlternateKey(x => new { x.AziendaId, x.Id });
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Attrezzature_Costo", "\"Costo\" >= 0");
                t.HasCheckConstraint("CK_Attrezzature_UnitaOraria", "\"TipoCosto\" <> 1 OR \"UnitaMisura\" = 'h'");
            });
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
