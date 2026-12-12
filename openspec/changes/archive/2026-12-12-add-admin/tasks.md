# Tasks

## 1. Backend: letture per giornata nell'area admin

- [x] 1.1 Aggiungere `GET admin/interventi/giornata?dipendenteId&data` in `MapInterventiAdmin` (`Funzionalita/Interventi.cs`): `InterventoAdminDto[]` della giornata del dipendente, avvisi calcolati come nell'elenco personale, 400 su `dipendenteId` assente o non trovato; verificare con test xUnit in `InterventiTests.cs` (solo interventi di quel dipendente e quella data, avviso oltre 10 ore, 400 per dipendente di un'altra azienda, 403 per Operatore, 404 per non dipendente)
- [x] 1.2 Aggiungere `MapAgendaAdmin` in `Funzionalita/CalendarioDipendente.cs` (`GET admin/agenda?dipendenteId&dal&al`, riuso di `LavoriDi`/`Ordinati`/`Voce`, stesso limite di giorni dell'agenda personale) e registrarlo in `Program.cs` sotto il gruppo admin; verificare con test xUnit (solo lavori non annullati assegnati a quel dipendente, 400 dipendente di altra azienda, 403 Operatore, 404 non dipendente)
- [x] 1.3 Test xUnit di regressione sul flusso "per conto di": `POST admin/interventi` con `lavoroPianificatoId` di un lavoro assegnato a Marco e `dipendenteId` di Marco → lavoro Svolto; stesso lavoro con `dipendenteId` di Luca (non assegnato) → 400; `PUT admin/interventi/{id}` senza `dipendenteId` mantiene il dipendente; verificare che `dotnet test` passi

## 2. Frontend: servizi

- [x] 2.1 Aggiungere `AdminInterventiService.giornata(dipendenteId, data)` e la funzione di mappatura `InterventoAdmin → Intervento` (senza importi) in `core/interventi.service.ts`; verificare con test Vitest della mappatura
- [x] 2.2 Aggiungere `AgendaService.elencoDi(dipendenteId, dal, al)` (solo online, senza cache locale) in `core/agenda.service.ts`; verificare con test Vitest (URL e parametri chiamati con `HttpTestingController`)
- [x] 2.3 Creare `AdminAssenzeService` (elenco con `dipendenteId`, crea, modifica senza `dipendenteId`, elimina) in `core/assenze.service.ts`; verificare con test Vitest delle chiamate HTTP

## 3. Frontend: filtro "Persona" nella scheda Oggi

- [x] 3.1 In `pagine/oggi/oggi.page.ts` aggiungere il filtro `ion-select` (solo `amministratore()`), le opzioni (sé + dipendenti attivi con RegistraOre), il query param `dipendente` conservato da `vaiA()` e ignorato per l'Operatore o se non valido; verificare con test Vitest in `oggi.page.spec.ts` (preimpostato su sé, nascosto all'Operatore, param conservato cambiando giorno)
- [x] 3.2 Con un'altra persona caricare interventi, assenze e agenda dalle API admin, azzerare proposte e coda, togliere le azioni di copia dal menu e mostrare il nome nel titolo della giornata; aprire le card su `/oggi/:id?dipendente=X` e "Registra" su `/oggi/nuovo?lavoro=…&data=…&dipendente=X`; verificare con test Vitest (sorgenti chiamate, proposte/coda/copia assenti, totale e avviso 10 ore della persona)
- [x] 3.3 Passare la persona a `ModaleAssenza` nei giorni futuri e nell'apertura delle assenze esistenti, con salvataggio via `AdminAssenzeService`; verificare con test Vitest (`modulo-assenza.spec.ts`: con `dipendenteId` usa le API admin, senza resta invariato)

## 4. Frontend: campo "Persona" nel modulo di aggiunta

- [x] 4.1 In `pagine/intervento/intervento.page.ts` introdurre `perConto`, il campo "Persona" (solo Amministratore, in creazione; testo in modifica) preimpostato dal param `dipendente`, condiviso con la scheda "Ferie o permessi"; con `perConto` leggere e salvare con `AdminInterventiService` (crea con `dipendenteId`, modifica senza), nascondere i colleghi presenti e tornare su `/oggi?data&dipendente` con la persona salvata; verificare con test Vitest in `intervento.page.spec.ts`
- [x] 4.2 Registrazione di un lavoro pianificato per conto di altri: voce letta da `AgendaService.elencoDi`; bozza che memorizza e ripristina la persona; con `perConto` niente coda offline e messaggio "Per registrare per un'altra persona serve la connessione" su errore di rete; verificare con test Vitest
- [x] 4.3 Verificare che per l'Operatore e per `/mese/intervento/:id` il modulo resti invariato: test Vitest esistenti verdi più un test che il campo "Persona" non compare all'Operatore

## 5. Integrazione e documentazione

- [x] 5.1 Test e2e Playwright (`frontend/e2e/interventi.spec.ts` o nuovo `oggi-amministratore.spec.ts`): l'Amministratore sceglie Luca nel filtro, registra un intervento su ieri, lo corregge e registra ferie future per Luca; Luca, collegato, vede intervento e ferie; un Operatore non vede il filtro; verificare che la suite e2e passi
- [x] 5.2 Aggiornare la documentazione utente in `docs/` (se esiste una guida della scheda Oggi o dell'area amministrativa) con il filtro "Persona"; verificare che i riferimenti alle schermate siano corretti
- [x] 5.3 Eseguire `openspec validate add-admin --strict`, `dotnet test` e `npm test` e verificare che siano verdi

## Workflow follow-up

- Prima dell'apply creare e spostarsi sul branch `add-admin`.
- Dopo l'implementazione e la revisione, archiviare il change con il workflow di archive.
