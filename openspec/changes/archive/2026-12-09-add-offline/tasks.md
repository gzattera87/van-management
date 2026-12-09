## 1. Backend

- [x] 1.1 Colonna `ChiaveClient` e migration `ChiaveClientInterventi`
- [x] 1.2 Creazione idempotente (200 su chiave esistente dello stesso dipendente, 409 se di altri)

## 2. Frontend

- [x] 2.1 Store IndexedDB con `idb`, un database per azienda, migrazione di versione
- [x] 2.2 `ConnessioneService` e barra di stato offline con età dei dati
- [x] 2.3 Cache di cataloghi, clienti e interventi delle ultime 4 settimane
- [x] 2.4 `CodaService`: accodamento, invio sequenziale, backoff, "Invia ora"
- [x] 2.5 Card "Da inviare" e "Da correggere" con modifica, rinvio e scarto
- [x] 2.6 Conferma del logout con coda non vuota

## 3. Test

- [x] 3.1 API: doppio invio con stessa chiave → 201 poi 200; chiave di un collega → 409
- [x] 3.2 Unit: backoff, ordine di invio, errore 4xx non blocca la coda
- [x] 3.3 e2e (Playwright `context.setOffline`): salvataggio offline, ritorno online, invio
- [x] 3.4 e2e: intervento rifiutato resta "Da correggere"
- [x] 3.5 Unit: coda inviata alla rotta dell'azienda d'origine dopo un cambio di azienda
