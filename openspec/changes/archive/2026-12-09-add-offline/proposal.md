## Why

Giardini in collina, ville con lunghi viali, seminterrati di condominio: la rete
manca spesso proprio dove si lavora. Se il salvataggio fallisce, l'intervento si
rimanda e si dimentica. L'app deve registrare gli interventi anche senza rete e
inviarli da sola appena possibile (stesso approccio già usato in gestione-casa).

## What Changes

- Avvio e consultazione offline: cataloghi, clienti con indirizzi e interventi
  delle ultime 4 settimane restano sul dispositivo, con l'indicazione
  "Offline · dati del 09/12 alle 07:42".
- Nuovi interventi offline in una **coda locale**, mostrati come "Da inviare".
- Invio automatico in ordine al ritorno della rete, all'apertura dell'app e con
  "Invia ora"; ripetizione in caso di errore di rete o del server.
- **Nessun doppione**: ogni intervento creato offline ha una chiave generata sul
  dispositivo che il server usa per riconoscere un invio ripetuto.
- Rifiuti gestiti: se il server rifiuta un intervento (mese in verifica, attrezzatura
  disattivata) resta in coda "Da correggere", modificabile o scartabile.
- Il logout con interventi non inviati chiede conferma.
- Fuori ambito: modifiche offline di interventi già inviati, conferma offline delle
  proposte di squadra, funzioni amministrative offline.

## Capabilities

### New Capabilities
- `offline`: cache locale, coda degli interventi, invio, errori, indicatori.

### Modified Capabilities
- `interventi`: creazione idempotente tramite chiave del client.

## Impact

- Migration: colonna `ChiaveClient` su `Intervento`.
- Frontend: IndexedDB (via `idb`), listener online/offline, service worker.
