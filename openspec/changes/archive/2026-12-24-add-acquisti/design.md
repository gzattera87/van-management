## Goals / Non-Goals

**Goals**: dal fabbisogno all'ordine in un minuto; un solo inserimento all'arrivo.

**Non-Goals**: richieste di offerta, invio automatico via email, resi a fornitore con documento, controllo della fattura riga per riga.

## Decisions

### D1. Modello
`OrdineFornitore` (`IDiAzienda`): Id, Anno, Numero, FornitoreId, Stato (Bozza 1, Inviato 2, Chiuso 3, Annullato 4), Data, ConsegnaPrevista NULL, Note
varchar(2000), Totale numeric(12,2), ChiavePdf, InviatoIl, audit, autore, xmin.

`RigaOrdineFornitore`: OrdineId, ArticoloId NULL, CommessaId NULL, CodiceFornitore, Descrizione, UnitaMisura, Quantita numeric(10,3) > 0,
PrezzoUnitario numeric(12,4), ScontoPercento, Importo numeric(12,2), Ordine.

`ArrivoMerce` (`IDiAzienda`): Id, OrdineId, Data, RiferimentoDdt varchar(60), Annullato bool, audit, autore.
`RigaArrivo`: ArrivoId, RigaOrdineId, Quantita, CostoUnitario numeric(12,4), MovimentoId NULL, CostoCommessaId NULL.

"Ricevuto in parte" non è uno stato salvato: si ricava dagli arrivi. Quando tutto è arrivato l'ordine passa a Chiuso; si può chiudere anche prima,
rinunciando al resto.

### D2. Cosa ordinare
```
in arrivo  = Σ ordini Inviati: max(0, ordinato − ricevuto)
da ordinare = max(0, impegnato + scorta minima − giacenza − in arrivo)
```
Esempio: impegnato 5, scorta 2, giacenza 3, in arrivo 1 → **3**. Data di bisogno: la prima `ArrivoPrevisto` tra le commesse che lo impegnano, meno i giorni
di consegna del fornitore. Raggruppamento per fornitore preferito; gli articoli senza fornitore stanno a parte. I materiali di budget
non gestiti a magazzino non compaiono.

### D3. Effetto degli arrivi
| Riga | Effetto |
|---|---|
| Articolo gestito a magazzino | movimento Carico al costo netto di sconto |
| Altro, con commessa | `CostoCommessa` AcquistoDiretto sul fornitore |
| Altro, senza commessa | nessuno |

Un arrivo non si modifica: si annulla, stornando movimenti e costi generati. Annullarlo è rifiutato se la commessa ha il consuntivo chiuso.
Quantità oltre l'ordinato: ammessa con conferma.

### D4. Prezzi
Se il costo all'arrivo differisce da `ArticoloFornitore.Prezzo`, l'app propone di aggiornarlo. Non lo fa da sola, perché può essere una promozione.

### D5. Endpoint
Sotto `/api/v1/aziende/{aziendaId}/gestione`.

| Metodo | Path |
|---|---|
| GET | /acquisti/da-ordinare |
| POST | /acquisti/ordini/da-fabbisogno `{ fornitoreId, righe }` |
| GET, POST, PUT, DELETE | /acquisti/ordini · /acquisti/ordini/{id} |
| POST | /acquisti/ordini/{id}/invia · /chiudi · /annulla |
| GET | /acquisti/ordini/{id}/pdf |
| POST | /acquisti/ordini/{id}/arrivi · /acquisti/arrivi/{id}/annulla |

## Risks / Trade-offs

- Se l'arrivo non si registra, la merce risulta in ritardo e il fabbisogno resta corretto: meglio di una giacenza inventata.
- Il trasporto non è ripartito sul costo degli articoli: si registra come riga libera o costo di commessa.
