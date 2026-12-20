## Why

Il preventivo è il primo documento che vede il cliente e l'origine del budget di commessa. Deve
servire sia per un allestimento completo, con sezioni e opzioni, sia per una piccola
manutenzione da scrivere in un minuto.

## What Changes

- **Editor** con sezioni e righe: articoli, assiemi, manodopera, righe libere e note.
- **Modalità rapida** per i piccoli lavori: stesse regole, righe senza sezioni.
- **Opzioni**: sezioni facoltative, fuori dal totale finché non vengono scelte.
- **Sconti** di riga e finali, riepilogo IVA per aliquota.
- **Margine** visibile in ufficio, mai nel PDF.
- **Stati e revisioni**: un preventivo inviato non si modifica, se ne crea una revisione.
- **PDF** con logo, conservato così com'era al momento dell'invio.
- All'accettazione il potenziale diventa cliente. La commessa nascerà con `add-ordini-commesse`.

## Capabilities

### New Capabilities

- `preventivi`: composizione, calcoli, stati, revisioni, PDF.

## Impact

- Migration: `Preventivo`, `SezionePreventivo`, `RigaPreventivo`, `Numeratore`.
- Primo uso di `IArchivioFile` per i documenti e di `IGeneratorePdf`.
- **Da provare con Mattia prima di archiviare**: l'editor è il punto più a rischio dell'app.
