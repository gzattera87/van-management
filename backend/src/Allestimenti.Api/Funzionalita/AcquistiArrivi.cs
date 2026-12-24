using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>
/// Arrivi: carichi, costi di commessa e stato dell'ordine nella stessa transazione. Si blocca prima l'ordine, poi i saldi
/// degli articoli in ordine di Id.
/// </summary>
public static partial class AcquistiEndpoints
{
    public const string DaArrivo = "Viene da un arrivo: annulla l'arrivo dall'ordine";

    private static void MapArrivi(RouteGroupBuilder g)
    {
        g.MapPost("/ordini/{id:int}/arrivi", RegistraArrivoAsync).Valida<ArrivoRequest>();
        g.MapPost("/arrivi/{id:int}/annulla", AnnullaArrivoAsync);
    }

    private static Task<IResult> RegistraArrivoAsync(int id, ArrivoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var registro = new RegistroMagazzino(db, ctx);
        return registro.EseguiAsync(async () =>
        {
            await BloccaOrdineAsync(db, azienda.Id, id, ct);
            var ordine = await CaricaAsync(db, id, ct) ?? throw new MagazzinoException(Results.NotFound());
            if (ordine.Stato != StatoOrdine.Inviato)
                throw new MagazzinoException(Esiti.Conflitto("La merce si registra solo su un ordine inviato"));
            var oggi = await db.OggiAsync(azienda.Id, clock, ct);
            if (req.Data > oggi) throw new MagazzinoException(Esiti.Campo("data", "La data non può essere futura"));
            var data = req.Data ?? oggi;
            var ddt = CommesseEndpoints.Pulito(req.RiferimentoDdt);

            var righeOrdine = ordine.Righe.ToDictionary(r => r.Id);
            var ricevuto = await db.RicevutoAsync([id], ct);
            var eccedenze = new List<string>();
            foreach (var (r, i) in req.Righe!.Select((r, i) => (r, i)))
            {
                if (!righeOrdine.TryGetValue(r.RigaOrdineId, out var riga))
                    throw new MagazzinoException(Esiti.Campo($"righe[{i}].rigaOrdineId", "La riga non è di questo ordine"));
                if (ricevuto.GetValueOrDefault(riga.Id) + r.Quantita > riga.Quantita) eccedenze.Add(riga.Descrizione);
            }
            if (eccedenze.Count > 0 && !req.Conferma)
                throw new MagazzinoException(Results.Problem(statusCode: 409, type: "oltre-ordinato",
                    title: $"È più dell'ordinato ({string.Join(", ", eccedenze)}): conferma per registrarlo"));

            var causale = $"Ordine {ordine.Numero}/{ordine.Anno}" + (ddt is null ? "" : $" · DDT {ddt}");
            var arrivo = new ArrivoMerce { OrdineId = id, Data = data, RiferimentoDdt = ddt };
            var arrivati = new Dictionary<int, decimal>(); // ultimo costo per articolo, per la proposta di prezzo
            foreach (var r in req.Righe!.OrderBy(r => righeOrdine[r.RigaOrdineId].ArticoloId ?? 0).ThenBy(r => r.RigaOrdineId))
            {
                var riga = righeOrdine[r.RigaOrdineId];
                var netto = CalcolatoreAcquisti.CostoNetto(riga.PrezzoUnitario, riga.ScontoPercento);
                var costo = r.CostoUnitario ?? netto;
                var effetto = new RigaArrivo { RigaOrdineId = riga.Id, Quantita = r.Quantita, CostoUnitario = costo };
                var gestito = riga.ArticoloId is { } a
                    && await db.Articoli.Where(x => x.Id == a).Select(x => x.GestitoAMagazzino).FirstAsync(ct);
                if (riga.ArticoloId is { } articolo && (r.CostoUnitario is not null || netto > 0)) arrivati[articolo] = costo;

                if (gestito)
                {
                    var saldo = await registro.BloccaAsync(riga.ArticoloId!.Value, ct);
                    var movimento = await registro.RegistraAsync(saldo, new MovimentoMagazzino
                    {
                        Tipo = TipoMovimento.Carico, Data = data, Quantita = r.Quantita,
                        // Ordinato senza prezzo e nessun costo indicato: sconosciuto, non zero.
                        CostoUnitario = r.CostoUnitario ?? (netto > 0 ? netto : null),
                        Causale = causale.Length > 200 ? causale[..200] : causale,
                    }, ct);
                    effetto.MovimentoId = movimento.Id;
                }
                else if (riga.CommessaId is { } commessa)
                {
                    if (await db.ConsuntivoChiusoAsync(commessa, ct))
                        throw new MagazzinoException(Esiti.Conflitto(ConsuntivoEndpoints.Chiuso));
                    var importo = Math.Round(r.Quantita * costo, 2, MidpointRounding.AwayFromZero);
                    if (importo > ImportoMassimo)
                        throw new MagazzinoException(Esiti.Campo("righe", "Importi troppo grandi"));
                    if (importo > 0)
                    {
                        var voce = new CostoCommessa
                        {
                            CommessaId = commessa, Tipo = TipoCostoCommessa.AcquistoDiretto, Descrizione = riga.Descrizione,
                            FornitoreId = ordine.FornitoreId, Data = data, Importo = importo, Riferimento = ddt,
                        };
                        voce.Firma(ctx, true);
                        db.CostiCommessa.Add(voce);
                        await db.SaveChangesAsync(ct);
                        effetto.CostoCommessaId = voce.Id;
                    }
                }
                arrivo.Righe.Add(effetto);
                ricevuto[riga.Id] = ricevuto.GetValueOrDefault(riga.Id) + r.Quantita;
            }

            arrivo.Firma(ctx, true);
            db.ArriviMerce.Add(arrivo);
            if (ordine.Righe.All(r => ricevuto.GetValueOrDefault(r.Id) >= r.Quantita)) ordine.Stato = StatoOrdine.Chiuso;
            ordine.Firma(ctx, false);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new EsitoArrivoDto((await SchedaAsync(db, id, azienda.Id, clock, ct))!,
                await PrezziAsync(db, ordine.FornitoreId, arrivati, ct)));
        }, ct);
    }

    /// <summary>Solo dove il fornitore ha già un prezzo registrato e il costo arrivato è diverso (design D4).</summary>
    private static async Task<List<PrezzoDaAggiornareDto>> PrezziAsync(AllestimentiDbContext db, int fornitoreId,
        Dictionary<int, decimal> costi, CancellationToken ct)
    {
        var ids = costi.Keys.ToList();
        var prezzi = await (from f in db.ArticoliFornitori.AsNoTracking()
                            join a in db.Articoli on f.ArticoloId equals a.Id
                            where f.SoggettoId == fornitoreId && ids.Contains(f.ArticoloId)
                            orderby a.Codice
                            select new { f.ArticoloId, a.Codice, a.Descrizione, f.Prezzo, f.CodiceFornitore, f.GiorniConsegna, f.Preferito })
            .ToListAsync(ct);
        return [.. prezzi.Where(p => p.Prezzo != costi[p.ArticoloId]).Select(p => new PrezzoDaAggiornareDto(p.ArticoloId,
            p.Codice, p.Descrizione, fornitoreId, p.Prezzo, costi[p.ArticoloId], p.CodiceFornitore, p.GiorniConsegna,
            p.Preferito))];
    }

    private static Task<IResult> AnnullaArrivoAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var registro = new RegistroMagazzino(db, ctx);
        return registro.EseguiAsync(async () =>
        {
            var ordineId = await db.ArriviMerce.Where(a => a.Id == id).Select(a => (int?)a.OrdineId).FirstOrDefaultAsync(ct)
                ?? throw new MagazzinoException(Results.NotFound());
            await BloccaOrdineAsync(db, azienda.Id, ordineId, ct);
            // Dopo il blocco: un secondo annullamento contemporaneo vede il primo.
            var arrivo = await db.ArriviMerce.Include(a => a.Righe).FirstAsync(a => a.Id == id, ct);
            if (arrivo.Annullato) throw new MagazzinoException(Esiti.Conflitto("L'arrivo è già annullato"));

            var idCosti = arrivo.Righe.Select(r => r.CostoCommessaId).OfType<int>().ToList();
            var costi = await db.CostiCommessa.Where(c => idCosti.Contains(c.Id)).ToListAsync(ct);
            foreach (var commessa in costi.Select(c => c.CommessaId).Distinct())
                if (await db.ConsuntivoChiusoAsync(commessa, ct))
                    throw new MagazzinoException(Esiti.Conflitto(ConsuntivoEndpoints.Chiuso));

            var idMovimenti = arrivo.Righe.Select(r => r.MovimentoId).OfType<int>().ToList();
            var carichi = await db.MovimentiMagazzino.AsNoTracking().Where(m => idMovimenti.Contains(m.Id))
                .OrderBy(m => m.ArticoloId).ThenByDescending(m => m.Id).ToListAsync(ct);
            var oggi = await db.OggiAsync(azienda.Id, clock, ct);
            foreach (var carico in carichi)
            {
                var saldo = await registro.BloccaAsync(carico.ArticoloId, ct);
                await registro.RegistraAsync(saldo, new MovimentoMagazzino
                {
                    Tipo = TipoMovimento.Storno, Data = oggi, Quantita = -carico.Quantita,
                    CostoUnitario = carico.CostoUnitario, StornoDiId = carico.Id,
                }, ct);
            }

            foreach (var riga in arrivo.Righe) riga.CostoCommessaId = null;
            db.CostiCommessa.RemoveRange(costi);
            arrivo.Annullato = true;
            arrivo.Firma(ctx, false);
            // Le quantità tornano in arrivo, anche se l'ordine era chiuso.
            var ordine = await db.OrdiniFornitore.FirstAsync(o => o.Id == ordineId, ct);
            if (ordine.Stato == StatoOrdine.Chiuso) ordine.Stato = StatoOrdine.Inviato;
            ordine.Firma(ctx, false);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await SchedaAsync(db, ordineId, azienda.Id, clock, ct));
        }, ct);
    }
}
