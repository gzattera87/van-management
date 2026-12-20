## Why

Un allestimento si ripete con poche differenze. Se materiali e ore stanno in una distinta, il
preventivo si compone in pochi minuti, il costo è noto prima di iniziare e la commessa sa già
cosa prelevare e quali lavorazioni fare.

## What Changes

- **Distinta base** per gli articoli di tipo Assieme: materiali con quantità e scarto, fasi di
  lavoro con i minuti previsti.
- **Sottodistinte**: un assieme può contenerne altri.
- **Versioni**: una bozza si attiva e archivia la precedente; i documenti restano legati alla
  versione usata.
- **Calcolo** di costo, prezzo suggerito, ore e peso.
- **"Dove è usato"**: in quali distinte compare un articolo.

## Capabilities

### New Capabilities

- `distinte-base`: composizione, versioni, calcoli.

## Impact

- Migration: `DistintaBase`, `RigaDistinta`, `FaseDistinta`.
- Dipende da `add-articoli`. Usata da `add-preventivi` e poi da commesse e magazzino.
