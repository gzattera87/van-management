## Why

Oggi ci si accorge che manca un pezzo quando serve. Con budget, giacenze e date il sistema sa già cosa manca: basta trasformarlo in un ordine e
registrare gli arrivi, che diventano carichi di magazzino senza ribattere nulla.

## What Changes

- **Cosa ordinare**: fabbisogno delle commesse e scorte minime, raggruppati per fornitore.
- **Ordini a fornitori** con PDF, stato e consegna prevista.
- **Arrivi**, anche parziali, che generano i carichi o i costi di commessa.
- **In arrivo** nelle giacenze e avviso sui ritardi.
- **Prezzi di acquisto** aggiornati su proposta.

## Capabilities

### New Capabilities

- `ordini-fornitori`, `arrivi-merce`.

### Modified Capabilities

- `magazzino`: quantità in arrivo.

## Impact

- Migration `Acquisti`: `OrdiniFornitore`, `RigheOrdineFornitore`, `ArriviMerce`, `RigheArrivo`.
- `TipoDocumento.OrdineFornitore = 4`; nuovo modello in `IGeneratorePdf`.
