## Why

Ogni lavoro riguarda un veicolo, e lo stesso veicolo torna per manutenzioni e aggiunte. Serve
una scheda che ne raccolga dati tecnici e storico, indipendente dal proprietario del momento.

## What Changes

- Anagrafica **Veicoli**: telaio, targa, marca, modello, allestimento di base, masse, posti, chilometri.
- **Proprietario** collegato ai soggetti, con storico dei passaggi.
- Scheda veicolo con i lavori collegati (dalle change successive).
- Il modello prevede che un domani il veicolo sia **dell'azienda** (acquisto, allestimento,
  rivendita). La funzione resta spenta: l'API accetta solo veicoli di clienti.

## Capabilities

### New Capabilities

- `veicoli`: anagrafica, proprietà e storico.

## Impact

- Migration: `Veicolo`, `ProprietaVeicolo`.
- Nessuna parte di green-sheets riusabile (`Mezzo` era il furgone aziendale).
