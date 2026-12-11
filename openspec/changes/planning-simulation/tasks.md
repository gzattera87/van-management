# Tasks

## 0. Preparazione

- [x] 0.1 Creare e spostarsi sul branch `planning-simulation`; verifica: `git branch --show-current` restituisce `planning-simulation`

## 1. Backend — Entità e migration della lista lavori

- [x] 1.1 Entità `LavoroDaFare` in `Rapportini.Domain/Entita` (`IDiAzienda`, `IConAudit`) e proprietà `LavoroPianificato.LavoroDaFareId`; mapping nel DbContext con FK composite, check `StimaMinuti > 0` e date coerenti, indici `(AziendaId, Chiuso, EntroIl)` e `(AziendaId, LavoroDaFareId)` (design D1); verifica: la soluzione compila
- [x] 1.2 Migration EF Core `AddListaLavori`; verifica: test Testcontainers `MigrazioneListaLavoriTests` che applica le migration, controlla che stima 0 e `EntroIl < NonPrimaDel` violino i check, che un lavoro pianificato esistente abbia `LavoroDaFareId` null e che cancellare una voce collegata fallisca (RESTRICT)

## 2. Backend — API della lista lavori

- [x] 2.1 Query aggregata dell'avanzamento (minuti pianificati × assegnati sui lavori non annullati, residuo, oltre, stima) e derivazione di `StatoLavoroDaFare` e `Scaduta` (design D2); verifica: test Testcontainers sugli scenari di "Avanzamento di una voce" (in parte, squadra, oltre la stima, collegato annullato, collegato senza durate)
- [x] 2.2 `Funzionalita/ListaLavori.cs`: DTO, validatore FluentValidation, GET elenco con filtri e ordinamento, GET dettaglio, POST, PUT (design D3); verifica: test API su voce completa, voce minima, stima 0 o non multipla del passo → 400, date invertite → 400, indirizzo di un altro cliente → 400, preferito disattivato o senza RegistraOre → 400, ordine per scadenza con le voci senza data in fondo, stima aumentata che riporta la voce In parte
- [x] 2.3 Endpoint chiudi, riapri, elimina (409 con lavori collegati anche annullati); verifica: test API su chiusura con residuo, riapertura, eliminazione di voce usata (409) e non usata (204), filtri Aperte/Chiuse/Tutte
- [x] 2.4 Test di isolamento e permessi della lista: Operatore → 403, utente non dipendente → 404, id di una voce di un'altra azienda → 404, riferimenti (cliente, indirizzo, tipo attività, preferito) di un'altra azienda → 400, JSON senza campi di prezzo; verifica: `dotnet test` verde
- [x] 2.5 `VerificaUtilizzoInterventi.InUsoAsync` considera anche `LavoriDaFare` per cliente, indirizzo, tipo di attività e dipendente; verifica: test API che eliminare un indirizzo o un cliente usato solo dalla lista lo disattiva invece di cancellarlo

## 3. Backend — Collegamento dei lavori pianificati alla lista

- [x] 3.1 `LavoroPianificatoRequest` con `LavoroDaFareId` facoltativo in coda, `LavoroPianificatoDto` con id e descrizione della voce, validazione (azienda, stesso cliente, voce aperta salvo collegamento già esistente), duplica che copia il collegamento; verifica: test API su creazione da voce (residuo scende di 4 h), voce di un altro cliente → 400, voce chiusa su lavoro nuovo → 400, voce di un'altra azienda → 400, spostamento di un lavoro già collegato a una voce chiusa consentito, collegamento tolto in modifica (ore tornano residue), richiesta senza il campo (client vecchi) invariata

## 4. Backend — Algoritmo di simulazione

- [x] 4.1 Tipi di input/output e funzione pura `SimulatorePianificazione.Simula` in `Rapportini.Domain/Pianificazione` con haversine, ordine di urgenza, finestra delle date, blocco minimo, collocazione greedy con priorità preferito → continuità → zona → giorno → id (design D5); verifica: unit test xUnit su voce di più giorni (8+8+4 a Luca), voce divisa tra due dipendenti per scadenza, capienza contesa (scadenza prima), inizio a metà settimana, inizio dopo la settimana, scadenza non rispettabile, ritaglio da 30 minuti non usato, ferie, preferito libero e preferito in ferie (`NonAlPreferito`)
- [x] 4.2 Giro della giornata e ore di inizio (nearest-neighbour dalla sede, coordinate mancanti in coda con `PosizioneSconosciuta`, inizio dopo l'ultimo lavoro con ora già pianificato) e segnalazione `Scaduta`; verifica: unit test su "Due zone" (Monza/Lecco raggruppate), ordine del giro, prima proposta alle 8:00, inizio dopo un lavoro esistente 8–11, indirizzo senza coordinate, voce scaduta collocata per prima, determinismo (due esecuzioni con input identico danno lo stesso risultato)

## 5. Backend — API di simulazione e conferma

- [x] 5.1 `POST /admin/lavori-pianificati/simulazione` in `Funzionalita/SimulazionePianificazione.cs`: caricamento di voci aperte con residuo, dipendenti, capienza residua da `OccupazioneLavori`, ultime ore di fine, sede; giorni `max(lunedì, oggi)..venerdì`; occupazione risultante con le proposte (design D4); verifica: test Testcontainers su settimana futura (nessun lavoro creato), settimana in corso di giovedì (solo gio–ven), settimana passata → 400, `lunedi` non lunedì → 400, nessuna proposta nel weekend, voci chiuse o a 0 h escluse, giornata già occupata 3 h (max 5 h proposte), `IServizioGeografico` sostituito da un fake che fallisce il test se chiamato
- [x] 5.2 `POST /admin/lavori-pianificati/simulazione/conferma`: rivalidazione completa e creazione in transazione di un lavoro per proposta con assegnazione, attività prevista e collegamento; verifica: test API su conferma di 5 proposte (5 lavori Pianificati collegati, visibili nell'agenda del dipendente, residuo aggiornato), voce chiusa nel frattempo → 409 senza lavori creati, residuo insufficiente → 409, data fuori finestra / minuti non multipli / dipendente senza RegistraOre → 400 senza lavori creati
- [x] 5.3 Test di isolamento e permessi della simulazione: Operatore → 403 su simulazione e conferma, utente non dipendente → 404, conferma con voce o dipendente di un'altra azienda → 400, simulazione che ignora voci, assenze e lavori di un'altra azienda, JSON senza campi di prezzo; verifica: `dotnet test` verde

## 6. Frontend — Lista lavori

- [x] 6.1 Modelli `LavoroDaFare*`, `Simulazione*`, `Proposta*` in `core/modelli.ts` e metodi del servizio (elenco, dettaglio, crea, modifica, chiudi, riapri, elimina, simula, conferma); verifica: test Vitest con `HttpTestingController` su URL, metodi e corpi
- [x] 6.2 Valore "Lista" nel selettore della schermata Pianificazione (memorizzato come le altre viste) con elenco, filtri stato/cliente/preferito, avanzamento "pianificate / stima" con barra, badge "Scaduta" e segnalazione delle ore oltre la stima; verifica: test Vitest della pagina su ordine, filtro "Chiuse" e badge
- [x] 6.3 Modale `lavoro-da-fare.modal.ts` (creazione/modifica, stima in ore con step pari al passo, indirizzi del cliente scelto, preferiti solo tra chi registra ore, Chiudi/Riapri/Elimina con gestione del 409); verifica: test Vitest su validazioni lato client, corpo inviato in minuti e messaggio del 409 in eliminazione
- [x] 6.4 Select facoltativa "Dalla lista lavori" in `lavoro-pianificato.modal.ts` con le voci aperte del cliente scelto, precompilazione di attività e note se vuote, reset al cambio di cliente; verifica: test Vitest della modale

## 7. Frontend — Simulazione e anteprima

- [x] 7.1 Funzioni pure in `core/pianificazione.service.ts` per l'anteprima: occupazione al netto delle proposte escluse e raggruppamento delle proposte per dipendente×giorno; verifica: test Vitest (esclusione di una proposta da 4 h abbassa di 4 h dipendente e squadra)
- [x] 7.2 Pulsante "Simula settimana" nella vista settimanale, stato `anteprima`/`esclusi`, proposte in griglia ed elenco con stile "Proposta" e toggle di esclusione, segnalazioni (Scaduta, Non al preferito, Posizione sconosciuta), barra con riepilogo, non collocate con motivo, "Scarta" e "Conferma", messaggio "Nessun lavoro da proporre per questa settimana", chiusura dell'anteprima al cambio di settimana o vista con conferma; verifica: test Vitest della pagina su anteprima, esclusione, scarta (nessuna chiamata di conferma) e conferma (solo proposte incluse inviate, ricarica della settimana)
- [x] 7.3 Gestione del 409 alla conferma con avviso e pulsante "Rilancia simulazione"; verifica: test Vitest

## 8. Verifica d'insieme

- [x] 8.1 E2E Playwright `frontend/e2e/pianificazione-simulazione.spec.ts`: l'Amministratore crea due voci nella lista, simula la settimana, esclude una proposta, conferma, trova i lavori nella griglia, ne sposta uno a mano e vede l'avanzamento aggiornato nella lista; verifica: `npx playwright test pianificazione-simulazione` verde
- [x] 8.2 Suite complete: `dotnet test`, `npx vitest run`, `npx ng build` e `openspec validate planning-simulation --strict`; verifica: tutti verdi

## Workflow follow-up

- Archiviare il change dopo la revisione (`openspec archive planning-simulation`) e verificare le spec risultanti in `openspec/specs/lista-lavori`, `openspec/specs/simulazione-pianificazione` e `openspec/specs/pianificazione-lavori`.
