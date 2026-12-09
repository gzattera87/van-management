## 1. Backend

- [ ] 1.1 Colonna `ChiaveClient` e migration `ChiaveClientInterventi`
- [ ] 1.2 Creazione idempotente (200 su chiave esistente dello stesso dipendente, 409 se di altri)

## 2. Frontend

- [ ] 2.1 Store IndexedDB con `idb`, un database per azienda, migrazione di versione
- [ ] 2.2 `ConnessioneService` e barra di stato offline con età dei dati
- [ ] 2.3 Cache di cataloghi, clienti e interventi delle ultime 4 settimane
- [ ] 2.4 `CodaService`: accodamento, invio sequenziale, backoff, "Invia ora"
- [ ] 2.5 Card "Da inviare" e "Da correggere" con modifica, rinvio e scarto
- [ ] 2.6 Conferma del logout con coda non vuota

## 3. Test

- [ ] 3.1 API: doppio invio con stessa chiave → 201 poi 200; chiave di un collega → 409
- [ ] 3.2 Unit: backoff, ordine di invio, errore 4xx non blocca la coda
- [ ] 3.3 e2e (Playwright `context.setOffline`): salvataggio offline, ritorno online, invio
- [ ] 3.4 e2e: intervento rifiutato resta "Da correggere"
- [ ] 3.5 Unit: coda inviata alla rotta dell'azienda d'origine dopo un cambio di azienda
