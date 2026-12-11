# Tasks

## 1. Frontend — cache e servizio condiviso

- [x] 1.1 Prima dell'apply: creare e spostarsi sul branch `add-new-from-lookups`; verificare con `git branch --show-current`
- [x] 1.2 `CataloghiService`: aggiungere `aggiungiAttivita`, `aggiungiAttrezzatura`, `aggiungiMezzo` (mappatura sul formato senza prezzi + `aggiornaLocale`); verificare con test in `cataloghi.service.spec.ts` (voce in coda, nessun campo prezzo, ETag azzerato)
- [x] 1.3 `ClientiService`: aggiungere `aggiungiCliente(Cliente)` e `aggiungiIndirizzo(clienteId, IndirizzoCliente)` con mappatura su `ClienteOperatore`/`IndirizzoOperatore` (solo indirizzi attivi, niente dati fiscali); verificare con test in `clienti.service.spec.ts`
- [x] 1.4 Creare `shared/creazione-in-linea/creazione-in-linea.service.ts` (`crea(tipo, props)`: controllo rete con toast «Serve la connessione», import dinamico della modale, aggiornamento cache, ritorno della voce o `null`); verificare con test: salvato, annullato, offline (nessuna modale aperta)
- [x] 1.5 `ModaleCliente`: prop `nomeIniziale` che precompila il nome del nuovo cliente; verificare con test in `modali.spec.ts`

## 2. Frontend — direttiva per ion-select

- [x] 2.1 Creare `shared/creazione-in-linea/lookup-nuovo.directive.ts` (`ion-select[appLookupNuovo]`, sentinella `NUOVO = -1`, input `lookupProprieta`, output `scelto`, gestione di `[multiple]`); verificare con test: scelta normale inoltrata, sentinella mai inoltrata, annullamento ripristina il valore visualizzato, salvataggio emette il nuovo id, multiplo aggiunge l'id alla selezione
- [x] 2.2 Esportare la costante `NUOVO` e un frammento/convenzione per l'opzione «+ Nuovo…» visibile solo con `azienda.amministratore()`; verificare con test che per l'Operatore l'opzione non sia renderizzata

## 3. Frontend — rapportino

- [x] 3.1 Campo Attività delle righe e campo «Aggiungi» attrezzatura con la direttiva (quest'ultimo visibile all'Amministratore anche con elenco vuoto); verificare con test in `intervento.page.spec.ts`: nuova attività selezionata nella riga e presente nelle altre righe, altri campi invariati
- [x] 3.2 Ricerca cliente: voce «+ Nuovo cliente» in fondo ai risultati (anche senza risultati) con `nomeIniziale`; al salvataggio `scegliCliente`; verificare con test (cliente scelto con indirizzo predefinito)
- [x] 3.3 Indirizzo: `ion-select` visibile all'Amministratore anche con un solo indirizzo, con «+ Nuovo…» (`clienteId`); verificare con test (indirizzo aggiunto e selezionato; Operatore con un indirizzo vede ancora il testo)
- [x] 3.4 Segment Mezzo con pulsante «+» e chip «+ Nuova» per attività e attrezzature; verificare con test (mezzo selezionato, chip aggiunge riga/utilizzo)
- [x] 3.5 Verificare con test che per l'Operatore nessuna opzione di creazione sia presente nel rapportino e che offline compaia «Serve la connessione» senza modifiche al modulo

## 4. Frontend — pianificazione e modali di anagrafica

- [x] 4.1 `lavoro-da-fare.modal.ts`: cliente, indirizzo, attività; «Preferito» resta senza creazione; verificare con test in `lavoro-da-fare.modal.spec.ts`
- [x] 4.2 `lavoro-pianificato.modal.ts`: cliente, indirizzo; «Dalla lista lavori» resta senza creazione; verificare con test in `lavoro-pianificato.modal.spec.ts`
- [x] 4.3 `ModaleAttrezzatura`: unità di misura con «+ Nuovo…» (`elencoUnita` diventa signal) e pagina Anagrafiche che rilegge gli elenchi a ogni chiusura; verificare con test in `modali.spec.ts`
- [x] 4.4 `ModaleCanone`: attività comprese (select multipla) con «+ Nuovo…»; verificare con test (nuova attività aggiunta alla selezione esistente)
- [x] 4.5 Verificare che i filtri (mese, pianificazione, lista lavori), il selettore azienda e le liste fisse restino `ion-select` normali (grep di `appLookupNuovo` limitato ai file previsti)

## 5. Verifica

- [x] 5.1 Eseguire lint, test (Vitest) e build del frontend senza errori
- [x] 5.2 Prova manuale da Amministratore: nuovo cliente dalla ricerca del rapportino senza perdere durata e mezzo; nuova unità di misura da Attrezzatura creata dal rapportino (modale su modale); prova offline; prova da Operatore (nessuna opzione)

## Workflow follow-up

- Aprire la PR, poi archiviare il change `add-new-from-lookups` dopo il merge.
