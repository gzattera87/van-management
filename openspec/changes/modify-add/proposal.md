## Why

Nella scheda Oggi il pulsante "+" apre un menu a ventaglio con due piccoli pulsanti
("Intervento" e "Assenza"): per registrare il lavoro, che è il caso di gran lunga
più frequente, servono due tocchi e bisogna mirare a un'etichetta piccola. Il gesto
non è lineare; meglio che "+" apra direttamente il modulo, con la possibilità di
passare alle ferie o ai permessi senza uscire.

## What Changes

- Il "+" della scheda Oggi non apre più il ventaglio di scelte: apre subito la
  schermata di aggiunta.
- La schermata di aggiunta ha due schede in alto: **Attività** (predefinita), con il
  modulo di nuovo intervento, e **Ferie o permessi**, con il modulo dell'assenza.
- I due moduli restano identici a oggi (campi, scelte rapide, proposta del cliente
  vicino, bozza, offline, regole del mese chiuso): cambia solo il modo in cui si aprono.
- Le altre strade verso il modulo di intervento (pulsante "Registra" di un lavoro
  pianificato, proposta di un collega, coda offline, notifica, modifica di un
  intervento esistente) aprono il modulo senza schede, come oggi.
- La modifica di un'assenza esistente (tocco sulla sua card) resta nella finestra
  modale attuale.

## Capabilities

### New Capabilities

_Nessuna._

### Modified Capabilities

- `inserimento-rapido`: nuovo requisito sull'apertura della schermata di aggiunta dal
  "+" della scheda Oggi, con le schede Attività e Ferie o permessi.

## Impact

- Frontend: `pagine/oggi/oggi.page.ts` (FAB senza `ion-fab-list`),
  `pagine/intervento/intervento.page.ts` (schede in creazione),
  `pagine/oggi/modale-assenza.ts` (estrazione del modulo in un componente
  riusabile, la modale resta per la modifica).
- Test: unit Vitest di Oggi e Intervento; e2e Playwright che oggi toccano
  `nuovo` → `nuovo-intervento` / `nuova-assenza` (assenze, interventi,
  inserimento-rapido, offline, sblocco-biometrico, chiusura-mensile).
- Nessun impatto su API, database o permessi.
