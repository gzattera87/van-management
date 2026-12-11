## Why

Compilando un rapportino, un lavoro da fare o un lavoro pianificato, se la voce di anagrafica che serve (un cliente nuovo, un indirizzo, un'attività, un'attrezzatura, un mezzo) non esiste ancora, l'Amministratore deve abbandonare il modulo, andare in Anagrafiche, crearla e ricominciare da capo, perdendo quanto già inserito. È lo stesso problema già risolto in gestione-casa con l'opzione «+ Nuovo…» nei lookup: lo portiamo qui con lo stesso comportamento.

## What Changes

- Nei campi di scelta collegati ad anagrafiche compare l'opzione **«+ Nuovo…»** (ultima voce, icona `add`). Scegliendola si apre **sopra** il modulo in corso la stessa modale di creazione usata in Anagrafiche; al salvataggio la nuova voce viene aggiunta all'elenco e **selezionata automaticamente**, senza perdere gli altri dati del modulo. Annullando, il campo torna al valore di prima.
- Copertura:
  - **Rapportino** (inserimento e modifica): ricerca cliente (voce «+ Nuovo cliente» in fondo ai risultati, con il testo cercato come nome proposto), indirizzo del cliente scelto, attività delle righe, «Aggiungi» attrezzatura o materiale, segment Mezzo (pulsante «+»), chip rapide di attività e attrezzature (chip «+ Nuova»).
  - **Lavoro da fare** e **lavoro pianificato**: ricerca cliente, indirizzo, attività.
  - **Modali di anagrafica**: unità di misura nella modale Attrezzatura, attività comprese nella modale Canone.
- L'opzione è visibile **solo all'Amministratore** dell'azienda corrente: l'Operatore vede i lookup come oggi (le anagrafiche restano amministrative).
- Offline l'opzione resta visibile ma, scelta, mostra «Serve la connessione» e non apre nulla; le voci già in cache restano selezionabili.
- La voce creata entra subito nelle cache locali (cataloghi e clienti) così compare anche negli altri campi dello stesso tipo e nelle schermate successive, anche offline.
- Fuori ambito: Dipendenti/Preferito/colleghi (si aggiungono con l'invito), voci della lista lavori, liste fisse (stato, tipo cliente, arrotondamento), filtri degli elenchi (mese, pianificazione, lista lavori), selettore azienda. Resta fuori anche il suggerimento di cliente/indirizzo da parte dell'Operatore (già previsto dalla spec `clienti`, non oggetto di questo change).

## Capabilities

### New Capabilities
- `lookup-anagrafiche`: comportamento comune dei campi di scelta collegati ad anagrafiche, con creazione in linea di una nuova voce da parte dell'Amministratore.

### Modified Capabilities
<!-- nessun requisito esistente cambia: modali di creazione, permessi e API restano invariati -->

## Impact

- Frontend (`frontend/src/app`): nuova direttiva condivisa per gli `ion-select` e piccolo helper per aprire le modali di creazione (nuova cartella `shared/`); adozione in `pagine/intervento/intervento.page.ts`, `pagine/pianificazione/lavoro-da-fare.modal.ts`, `pagine/pianificazione/lavoro-pianificato.modal.ts`, `pagine/anagrafiche/modali.ts` (Attrezzatura), `pagine/anagrafiche/modali-clienti.ts` (Canone, e nome iniziale per il nuovo cliente).
- `core/cataloghi.service.ts` e `core/clienti.service.ts`: metodi pubblici per aggiungere alla cache locale la voce creata.
- Riuso delle modali esistenti (`ModaleCliente`, `ModaleIndirizzo`, `ModaleAttivita`, `ModaleAttrezzatura`, `ModaleMezzo`, `ModaleUnitaMisura`) e di `AnagraficheService`.
- Nessuna modifica a backend, API o database.
