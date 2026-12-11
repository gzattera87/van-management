# Proposal

## Why

Sugli smartphone (per esempio Google Pixel 10a, circa 412 px di larghezza) l'Amministratore ha fino a sette schede
nella barra in basso, che escono dallo schermo: alcune funzioni non si vedono o non si toccano bene. La barra va
compattata tenendo in primo piano solo ciò che serve ogni giorno.

## What Changes

- L'Amministratore vede quattro schede, da sinistra a destra: "Oggi", "Pianificazione", "Gestione" e "Impostazioni"
  (tre, senza "Oggi", se non registra ore).
- Nuova pagina "Gestione" (`/gestione`, solo Amministratore): elenco delle funzioni che non hanno più una scheda
  propria, cioè Storico, Mese, Dashboard e Anagrafiche.
- Mentre si è in una di quelle funzioni (o in una sua sottopagina) resta evidenziata la scheda "Gestione"; toccandola
  si torna all'elenco.
- Gli indirizzi esistenti (`/mese`, `/storico`, ...) non cambiano: link delle notifiche e segnalibri continuano a
  funzionare.
- L'Amministratore che non registra ore continua ad aprire direttamente "Mese".
- L'Operatore non cambia: schede "Oggi" e "Storico".

La barra compatta vale su tutte le larghezze, anche tablet e desktop, non solo sul telefono.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `ruoli-permessi`: cambia il requisito "Navigazione in base al ruolo" (schede dell'Amministratore, area "Gestione",
  evidenziazione della scheda).

## Impact

- Solo frontend: `pagine/shell/shell.page.ts`, `app.routes.ts`, nuova pagina `pagine/gestione/`, test unitari della
  shell ed e2e `schede-per-ruolo.spec.ts` e `dashboard.spec.ts`.
- Nessuna modifica ad API, database, dipendenze o permessi.
- Dipendenza tra change: `add-planner` (completato, non ancora archiviato) modifica lo stesso requisito. Va
  archiviato prima di questo, altrimenti le specifiche principali perderebbero le modifiche di uno dei due.
