## Why

Un allestimento finito non si consegna finché la pratica non è completa, e un documento mancante si scopre spesso all'ultimo. Le regole per gli autocaravan sono state
chiarite due volte nel 2026, quindi l'elenco dei documenti deve poter cambiare senza modificare l'app.

## What Changes

- **Modelli di fascicolo** configurabili, per tipo di pratica.
- **Fascicolo della commessa**: voci da raccogliere, stato, allegati, responsabile.
- **Esito del collaudo** e data.
- **Peso dell'allestimento** confrontato con la portata del veicolo.
- **Archivio zip** con tutti i documenti.

## Capabilities

### New Capabilities

- `fascicolo-collaudo`: modelli, fascicolo, allegati, esito.
- `peso-allestimento`: calcolo e avviso.

### Modified Capabilities

- `veicoli`: lunghezza e data di prima immatricolazione.

## Impact

- Migration `Fascicoli`: `ModelliFascicolo`, `VociModello`, `Fascicoli`, `VociFascicolo`, `AllegatiFascicolo`; due colonne di `Veicoli`.
- **Il contenuto dei modelli va confermato dal tecnico che segue le pratiche di Mattia** prima dell'uso.
- I posti in officina sono passati a `add-pianificazione`.
