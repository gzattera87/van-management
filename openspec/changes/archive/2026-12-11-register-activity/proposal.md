# Proposal

## Why

Oggi una voce della lista lavori resta aperta anche quando i dipendenti hanno già registrato gli
interventi dei lavori pianificati collegati: l'Amministratore deve ricordarsi di chiuderla a mano,
altrimenti la voce continua a comparire tra i lavori da pianificare e la simulazione della settimana
la ripropone. Le ore effettivamente registrate devono chiudere la voce, con una regola scelta
dall'azienda.

## What Changes

- Nuova impostazione dell'azienda **"Chiusura delle voci della lista lavori"** con due modalità:
  - **Totale** (predefinita, anche per le aziende esistenti): basta un intervento registrato da un
    lavoro collegato alla voce, anche di una sola ora e anche se la stima era maggiore, e la voce
    risulta Chiusa;
  - **Parziale**: la voce si chiude solo quando le ore registrate raggiungono la stima (le ore
    registrate oltre la stima contano al massimo quanto la stima). Finché le ore registrate sono
    meno della stima la voce è nel nuovo stato **Parziale**: resta tra i lavori da pianificare e
    nella simulazione con le ore che mancano, e l'Amministratore può chiuderla a mano.
- **Ore registrate di una voce**: somma delle durate degli interventi collegati ai lavori pianificati
  della voce. Le ore residue diventano stima − ore registrate − ore pianificate dei lavori non ancora
  svolti; un'assegnazione svolta conta per le ore registrate, non più per quelle previste.
- La chiusura dalle ore registrate **non si salva: si ricalcola**. Se l'intervento collegato viene
  eliminato o spostato su un altro dipendente o cliente, o se cambia la modalità o la stima, la voce
  riprende lo stato calcolato. La chiusura manuale resta salvata come oggi.
- **Riapri** su una voce chiusa dalle ore registrate la tiene aperta finché l'Amministratore non la
  richiude a mano, anche se le ore registrate la chiuderebbero.
- La lista lavori mostra le ore registrate, lo stato Parziale, l'indicazione "Chiusa · ore registrate"
  e un nuovo filtro "Parziali"; la simulazione e il collegamento di nuovi lavori trattano come chiusa
  anche una voce chiusa dalle ore registrate.

## Capabilities

### New Capabilities
<!-- Nessuna: la chiusura dalle ore registrate fa parte della lista lavori. -->

### Modified Capabilities
- `lista-lavori`: avanzamento con le ore registrate, chiusura automatica in modalità totale, stato
  Parziale in modalità parziale, riapertura di una voce chiusa dalle ore registrate, consultazione con
  ore registrate e filtro Parziali.
- `impostazioni-azienda`: nuovo parametro della modalità di chiusura delle voci della lista lavori.
- `simulazione-pianificazione`: il calcolo della proposta esclude le voci chiuse dalle ore registrate e
  usa le ore residue al netto delle ore registrate (voci Parziali comprese).

## Impact

- Backend: enum `ModalitaChiusuraLavori` e colonna `Azienda.ModalitaChiusuraLavori`; colonna
  `LavoroDaFare.Riaperta`; `AvanzamentoLavori` in `Funzionalita/ListaLavori.cs` che calcola anche le
  ore registrate dalle assegnazioni con intervento; condizione di "voce chiusa" condivisa tra lista
  lavori, `LavoriPianificati.cs` (collegamento a una voce chiusa) e `SimulazionePianificazione.cs`
  (simulazione e conferma); `ImpostazioniDto` con il nuovo campo facoltativo; migration EF Core
  `AddChiusuraLavoriDaInterventi`; test xUnit + Testcontainers.
- Frontend: impostazioni con la scelta Totale/Parziale; lista lavori con ore registrate, badge
  Parziale, "Chiusa · ore registrate", filtro Parziali; modale della voce con Chiudi/Riapri anche per
  questi casi; `core/modelli.ts` e servizi; test Vitest ed e2e Playwright.
- API: solo aggiunte retrocompatibili (`modalitaChiusuraLavori` facoltativo nelle impostazioni,
  `minutiRegistrati`, `chiusuraAutomatica`, `riaperta` e valore `Parziale` nella voce, `stato=parziali`
  nel filtro). Il salvataggio degli interventi e i loro importi non cambiano; l'Operatore non riceve
  nulla di nuovo.
- Dati: con la modalità Totale predefinita, alla migration le voci aperte che hanno già interventi
  registrati dai lavori collegati risultano subito Chiuse.
