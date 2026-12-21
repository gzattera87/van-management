# Proposal

## Why

Tre piccole rifiniture emerse dall'uso: il menu laterale della Gestione occupa sempre
spazio anche su schermi dove serve ogni pixel (editor dei preventivi, distinte); la pagina
delle unità di misura è l'unica della Configurazione senza tasto «Indietro»; e l'importazione
da Excel copre solo dipendenti, unità di misura, articoli, clienti e fornitori, mentre
categorie, tipi di lavorazione e aliquote IVA vanno ancora inserite una a una.

## What Changes

- Il menu laterale della Gestione si può comprimere e riaprire con un pulsante nella barra
  superiore, così il contenuto usa tutta la larghezza; la scelta si ricorda sul dispositivo.
- La pagina «Unità di misura» mostra il tasto «Indietro» verso la Configurazione, come
  aliquote IVA, tipi di lavorazione e categorie.
- Importazione da Excel (modello, anteprima, conferma) anche per categorie di articolo, tipi di
  lavorazione e aliquote IVA, con il pulsante «Importa da Excel» nelle rispettive pagine.
  Permessi come la creazione: categorie ad Amministratore e Ufficio; tipi di lavorazione e
  aliquote IVA solo all'Amministratore.

## Capabilities

### New Capabilities
- `navigazione-gestione`: menu laterale della Gestione comprimibile, con scelta persistente.

### Modified Capabilities
- `import-excel`: nuove anagrafiche importabili (categorie di articolo, tipi di lavorazione,
  aliquote IVA) e relativi permessi.
- `unita-misura`: tasto «Indietro» nella pagina dell'elenco.

## Impact

- Frontend: `shell.page.ts` (split pane e pulsante), `unita-misura.page.ts`, `categorie.page.ts`,
  `tipi-lavorazione.page.ts`, `aliquote-iva.page.ts`, `importazioni.service.ts` (elenco `ANAGRAFICHE`),
  guardia `importazionePermessa`.
- Backend: tre nuovi tracciati in `Funzionalita/Importazioni` registrati in `ImportazioniEndpoints`
  (i due riservati all'Amministratore nel gruppo con policy `Amministratore`).
- Nessuna migrazione del database, nessuna nuova dipendenza.
