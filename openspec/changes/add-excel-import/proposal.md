# Proposal

## Why

All'avvio (e ogni volta che arriva una nuova azienda sulla piattaforma) l'Amministratore deve
inserire a mano decine di clienti con i loro indirizzi, i dipendenti, le attività, le
attrezzature e i mezzi: con le schede dell'app è lento e soggetto a errori, mentre questi dati
di solito esistono già in un foglio Excel. In "gestione-casa" l'importazione da modello Excel
(scarica modello → compila → anteprima con validazione → conferma) si è dimostrata comoda e la
replichiamo qui per le anagrafiche.

## What Changes

- Per ciascuna anagrafica — **clienti** (con indirizzi), **dipendenti**, **tipi di attività**,
  **attrezzature** e **mezzi** — l'Amministratore può scaricare un modello `.xlsx` dedicato,
  con intestazioni, menu a tendina per i valori fissi (tipo cliente, ruolo, tipo costo, Sì/No)
  e un foglio di istruzioni.
- Caricando il modello compilato riceve un'anteprima riga per riga **senza effetti**: ogni
  elemento è Valido, in Errore (con i motivi e il numero di riga del file) oppure Già presente.
  Le regole sono le stesse dei moduli dell'app (validatori esistenti).
- Gli elementi già presenti nell'azienda (stesso nome, email, targa o partita IVA/codice
  fiscale secondo l'anagrafica) **non vengono importati né aggiornati**: l'import inserisce
  solo elementi nuovi.
- Clienti: più righe con lo stesso nome formano un unico cliente con più indirizzi; il primo
  indirizzo è il predefinito. Le distanze degli indirizzi importati si calcolano dopo la
  conferma, a blocchi, con il ricalcolo già esistente.
- La conferma registra tutti gli elementi selezionati in un'unica transazione, dopo averli
  rivalidati: se uno non è più valido, non viene registrato nulla.
- Nella scheda Anagrafiche compare l'azione "Importa da Excel" che apre la pagina di
  importazione per l'anagrafica del segmento selezionato. Non disponibile offline.
- Nessuna modifica allo schema del database.

## Capabilities

### New Capabilities
- `import-excel`: importazione massiva delle anagrafiche dell'azienda (clienti con indirizzi,
  dipendenti, tipi di attività, attrezzature, mezzi) da modelli Excel, con anteprima,
  validazione, esclusione degli elementi già presenti e conferma tutto-o-niente.

### Modified Capabilities
<!-- Nessuna: le regole di clienti, dipendenti, tipi-attivita, attrezzature e mezzi restano
     invariate e vengono riusate; l'import è un nuovo canale di inserimento. -->

## Impact

- **Backend** (`Rapportini.Api`): nuova feature `Funzionalita/Importazioni/` con generatore
  dei modelli, lettore delle celle, tracciati per le cinque anagrafiche ed endpoint sotto
  `/api/v1/aziende/{aziendaId}/admin/importazioni/{anagrafica}/(modello|anteprima|conferma)`.
  Riusa ClosedXML (già dipendenza per il report Excel), i validatori FluentValidation
  esistenti (`ClienteValidator`, `IndirizzoValidator`, `DipendenteValidator`,
  `TipoAttivitaValidator`, `AttrezzaturaValidator`, `MezzoValidator`) e il collegamento
  dipendente ↔ utente per email.
- **Frontend**: nuova pagina `pagine/anagrafiche/importazione` con servizio dedicato, rotta
  protetta da `soloAmministratore`, azione nella scheda Anagrafiche.
- **Test**: xUnit + Testcontainers per lettura, validazione ed endpoint; Vitest per servizio e
  pagina; Playwright per il flusso completo.
- **Servizi esterni**: nessuna geocodifica durante la conferma; il calcolo delle distanze degli
  indirizzi importati usa `POST /admin/distanze/ricalcola` a blocchi, entro le quote già
  impostate.
- **Database**: nessuna migration.
