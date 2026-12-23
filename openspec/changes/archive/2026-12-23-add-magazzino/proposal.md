## Why

Serve sapere cosa c'è a scaffale, cosa è già promesso alle commesse e quanto materiale è finito davvero su ogni veicolo.
Il consuntivo dipende dai prelievi, quindi registrarli deve essere rapido anche da smartphone.

## What Changes

- **Movimenti** di carico, prelievo, reso e rettifica, mai modificabili: un errore si storna.
- **Giacenza, impegnato e disponibile** per articolo.
- **Costo medio ponderato**, che aggiorna il costo dell'articolo.
- **Prelievo dall'officina** partendo dai materiali previsti dalla commessa, anche senza rete.
- **Inventario** iniziale e periodico da Excel.
- **Valore del magazzino** a una data.

## Capabilities

### New Capabilities

- `magazzino`: movimenti, giacenze, costo medio, inventario.
- `prelievi-officina`: materiali delle commesse visti e prelevati dagli Operatori.

### Modified Capabilities

- `articoli`: costo aggiornato dai carichi.

## Impact

- Migration `Magazzino`: `MovimentiMagazzino`, `SaldiMagazzino`.
- Riguarda solo gli articoli con `GestitoAMagazzino`: viti, colle e minuteria possono restarne fuori.
- Estende la coda senza rete e il motore di importazione.
