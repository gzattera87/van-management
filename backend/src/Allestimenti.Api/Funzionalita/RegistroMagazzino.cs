using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Richiesta di magazzino rifiutata: la transazione si annulla e l'endpoint risponde con l'esito.</summary>
public sealed class MagazzinoException(IResult esito) : Exception
{
    public IResult Esito { get; } = esito;
}

/// <summary>
/// Unico punto che registra movimenti. Blocca il saldo dell'articolo (SELECT ... FOR UPDATE) prima di leggere o
/// scrivere: chi chiama con più articoli li passa in ordine di Id, per non bloccarsi a vicenda.
/// </summary>
public sealed class RegistroMagazzino(AllestimentiDbContext db, ContestoRichiesta ctx)
{
    public const string CausaleInventarioIniziale = "Inventario iniziale";
    public const string CausaleInventario = "Inventario";

    /// <summary>Esegue in una transazione (quella aperta, se c'è) e traduce i rifiuti e le scritture concorrenti.</summary>
    public async Task<IResult> EseguiAsync(Func<Task<IResult>> azione, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var esito = await azione();
            await tx.CommitAsync(ct);
            return esito;
        }
        catch (MagazzinoException e)
        {
            return e.Esito;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Esiti.Conflitto("I dati sono cambiati nel frattempo: ricarica e riprova");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Esiti.Conflitto("Movimento già registrato");
        }
    }

    /// <summary>L'articolo dell'azienda, gestito a magazzino; altrimenti 400.</summary>
    public async Task VerificaArticoloAsync(int articoloId, string campo, CancellationToken ct)
    {
        var gestito = await db.Articoli.AsNoTracking().Where(a => a.Id == articoloId)
            .Select(a => (bool?)a.GestitoAMagazzino).FirstOrDefaultAsync(ct);
        if (gestito is null) throw new MagazzinoException(Esiti.Campo(campo, "Articolo non valido"));
        if (gestito == false) throw new MagazzinoException(Esiti.Campo(campo, "L'articolo non è gestito a magazzino"));
    }

    /// <summary>Saldo (creato a zero se manca) con la riga bloccata fino alla fine della transazione.</summary>
    public async Task<SaldoMagazzino> BloccaAsync(int articoloId, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "SaldiMagazzino" ("ArticoloId", "AziendaId", "Giacenza", "CreatoIl", "ModificatoIl")
            VALUES ({articoloId}, {ctx.AziendaId}, 0, now(), now())
            ON CONFLICT ("ArticoloId") DO NOTHING
            """, ct);
        return await db.SaldiMagazzino
            .FromSql($"""SELECT * FROM "SaldiMagazzino" WHERE "ArticoloId" = {articoloId} FOR UPDATE""")
            .SingleAsync(ct);
    }

    /// <summary>
    /// Aggiunge il movimento e aggiorna saldo, costo medio e costo dell'articolo. Il saldo deve essere già bloccato.
    /// </summary>
    public async Task<MovimentoMagazzino> RegistraAsync(SaldoMagazzino saldo, MovimentoMagazzino m, CancellationToken ct)
    {
        var articolo = await db.Articoli.FirstAsync(a => a.Id == saldo.ArticoloId, ct);
        var medio = saldo.CostoMedio ?? articolo.Costo;

        // Prelievi e rettifiche escono o entrano al costo medio e non lo cambiano.
        if (m.Tipo is TipoMovimento.Prelievo or TipoMovimento.Rettifica) m.CostoUnitario = medio;
        var nuovo = m.CostoUnitario is null ? null : m.Tipo switch
        {
            TipoMovimento.Carico or TipoMovimento.Reso => CostoMedio.DopoEntrata(saldo.Giacenza, medio, m.Quantita, m.CostoUnitario),
            TipoMovimento.Storno => CostoMedio.DopoStorno(saldo.Giacenza, medio, m.Quantita, m.CostoUnitario),
            _ => null,
        };

        saldo.Giacenza += m.Quantita;
        if (nuovo is not null)
        {
            saldo.CostoMedio = nuovo;
            if (articolo.Costo != nuovo)
            {
                articolo.Costo = nuovo;
                articolo.Firma(ctx, false);
            }
        }

        m.ArticoloId = saldo.ArticoloId;
        m.Valore = CostoMedio.Valore(m.Quantita, m.CostoUnitario);
        m.GiacenzaDopo = saldo.Giacenza;
        m.CostoMedioDopo = saldo.CostoMedio ?? articolo.Costo;
        m.Firma(ctx, true);
        db.MovimentiMagazzino.Add(m);
        await db.SaveChangesAsync(ct);
        return m;
    }

    /// <summary>Quanto risulta prelevato su una commessa: prelievi meno resi e storni.</summary>
    public async Task<decimal> PrelevatoAsync(int commessaId, int articoloId, CancellationToken ct)
        => -await db.MovimentiMagazzino.Where(m => m.CommessaId == commessaId && m.ArticoloId == articoloId)
            .SumAsync(m => m.Quantita, ct);

    /// <summary>Costo medio dei prelievi non stornati dell'articolo sulla commessa: il costo a cui rientra un reso.</summary>
    public async Task<decimal?> CostoPrelieviAsync(int commessaId, int articoloId, CancellationToken ct)
    {
        var prelievi = await db.MovimentiMagazzino.AsNoTracking()
            .Where(m => m.CommessaId == commessaId && m.ArticoloId == articoloId && m.Tipo == TipoMovimento.Prelievo
                && !db.MovimentiMagazzino.Any(s => s.StornoDiId == m.Id))
            .Select(m => new { m.Quantita, m.CostoUnitario }).ToListAsync(ct);
        return CostoMedio.Media(prelievi.Select(p => (p.Quantita, p.CostoUnitario)));
    }

    /// <summary>
    /// Quantità contata (design D5): carico iniziale se l'articolo non ha movimenti, altrimenti rettifica per la
    /// differenza. Null se non c'è nulla da registrare.
    /// </summary>
    public async Task<MovimentoMagazzino?> ContaAsync(int articoloId, decimal contata, decimal? costo, DateOnly oggi,
        CancellationToken ct)
    {
        await VerificaArticoloAsync(articoloId, "articoloId", ct);
        var saldo = await BloccaAsync(articoloId, ct);
        var iniziale = !await db.MovimentiMagazzino.AnyAsync(m => m.ArticoloId == articoloId, ct);
        var differenza = contata - saldo.Giacenza;
        if (differenza == 0) return null;
        if (iniziale)
            costo ??= await db.Articoli.Where(a => a.Id == articoloId).Select(a => a.Costo).FirstAsync(ct);
        return await RegistraAsync(saldo, new MovimentoMagazzino
        {
            Tipo = iniziale ? TipoMovimento.Carico : TipoMovimento.Rettifica,
            Data = oggi,
            Quantita = differenza,
            CostoUnitario = iniziale ? costo : null,
            Causale = iniziale ? CausaleInventarioIniziale : CausaleInventario,
        }, ct);
    }
}
