## Why

È il motivo principale del progetto: sapere, per ogni veicolo, se si è guadagnato e dove si è sbagliata la stima. Le piccole
manutenzioni senza preventivo, inoltre, si fatturano in base a ciò che si è fatto.

## What Changes

- **Confronto** tra previsto ed effettivo per manodopera, materiali e altri costi, con il margine.
- **Costi esterni**: lavorazioni di terzi e acquisti diretti sulla commessa.
- **Proposta di fattura a consuntivo** per gli Interventi.
- **Chiusura del consuntivo**, che congela i risultati.
- **Cruscotto** delle commesse in corso e dei risultati per periodo.

## Capabilities

### New Capabilities

- `consuntivo-commessa`: costi esterni, confronto, margine, chiusura, proposta di fattura.
- `cruscotto`: indicatori per l'azienda.

## Impact

- Migration `Consuntivi`: `CostiCommessa`, `ConsuntiviCommessa`.
- Dipende da commesse, fatture, ore e magazzino.
- Si recuperano dal tag le parti grafiche di `dashboard.page.ts` e `tabella-ordinabile.ts`.
