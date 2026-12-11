# Tasks

## 0. Preparazione

- [x] 0.1 Creare e spostarsi sul branch `drag-and-drop`; verifica: `git branch --show-current` restituisce `drag-and-drop`

## 1. Backend — Endpoint di spostamento

- [x] 1.1 `SpostaLavoroRequest(DateOnly Data, int? DaDipendenteId, int? ADipendenteId)` e `SpostaLavoroValidator` (data obbligatoria, i due id entrambi presenti o entrambi assenti) in `Funzionalita/LavoriPianificati.cs`; verifica: test API con data mancante → 400 e con solo `daDipendenteId` → 400
- [x] 1.2 `POST /{id:int}/sposta` nel gruppo dei lavori pianificati: transazione + `BloccaAsync`, 404 se non trovato, 409 se Annullato, con interventi collegati, `daDipendenteId` non assegnato o `aDipendenteId` già assegnato; 400 se `aDipendenteId` non trovato, disattivato o senza RegistraOre; cambio di data e sostituzione dell'assegnazione, `Sequenza++`, `ModificatoDaId`; nessun salvataggio se nulla cambia; risposta `LavoroPianificatoDto` (design D1); verifica: test Testcontainers in `PianificazioneTests` sugli scenari "Cambio di giorno", "Cambio di dipendente", "Cambio di giorno e di dipendente insieme", "Lavoro collegato alla lista lavori" (residuo invariato), "Destinazione uguale all'origine", e sui 409/400 del requisito "Lavori e destinazioni non ammessi allo spostamento"
- [x] 1.3 Notifiche dello spostamento con `Istantanea` prima/dopo e `NotificaAsync`; verifica: test con il servizio notifiche fittizio già usato dai test dei lavori: Luca riceve "tolto", Anna "assegnato", Marco "spostato" per un lavoro futuro; nessuna notifica per destinazione uguale all'origine
- [x] 1.4 Test di isolamento e permessi di `sposta`: Operatore → 403, utente non dipendente → 404, id di un lavoro di un'altra azienda → 404, `aDipendenteId` di un'altra azienda → 400, JSON di risposta senza campi di prezzo; verifica: `dotnet test` verde

## 2. Frontend — Dipendenza e servizio

- [x] 2.1 Aggiungere `@angular/cdk` alla stessa versione di `@angular/core` (22.x) in `frontend/package.json`; verifica: `npm install` e `npx ng build` senza errori
- [x] 2.2 Modello `SpostaLavoroInput` in `core/modelli.ts` e metodo `sposta(id, input)` in `PianificazioneService`; verifica: test Vitest con `HttpTestingController` su URL `.../admin/lavori-pianificati/{id}/sposta`, metodo POST e corpo
- [x] 2.3 Funzioni pure in `core/pianificazione.service.ts`: `trascinabile(lavoro)` (non Annullato, nessun `interventoId`), `spostamento(lavoro, origine, destinazione)` (null se invariato o dipendente già assegnato) e `inverso(req, lavoro)` per l'Annulla, più l'applicazione ottimistica di uno spostamento a un `LavoroPianificato`; verifica: test Vitest su cambio di giorno, cambio di persona, entrambi, destinazione uguale, destinazione già assegnata, lavoro svolto o annullato non trascinabile, inverso che riporta alla situazione di partenza

## 3. Frontend — Trascinamento nella griglia

- [x] 3.1 In `pianificazione.page.ts`: `cdkDropListGroup` sulla tabella, `cdkDropList` per cella con dati `{ data, dipendenteId }`, ordinamento disattivato e predicato che rifiuta le celle di dipendenti già assegnati; `cdkDrag` sulle voci dei lavori con `cdkDragDisabled` (non trascinabile, anteprima, conferma o spostamento in corso) e ritardo touch 300 ms; proposte non trascinabili; stile durante il trascinamento (cella di destinazione evidenziata, `user-select: none`); verifica: test Vitest della pagina che simula `cdkDropListDropped` su un'altra cella e controlla la chiamata `sposta` con data e dipendenti corretti
- [x] 3.2 Gestione del rilascio (design D3): conferma con `AlertController` quando cambia la data di un lavoro con altri assegnati, aggiornamento ottimistico, sostituzione con il DTO, ricarica dell'occupazione, toast "Lavoro spostato" con "Annulla" che invia lo spostamento inverso, errore → toast con il messaggio dell'API e ricarica della settimana; click successivo al rilascio ignorato; verifica: test Vitest su conferma mostrata/non mostrata (squadra con cambio di data vs cambio di sola persona), conferma annullata senza chiamata, Annulla che chiama `sposta` con la richiesta inversa, 409 che ricarica la settimana, tocco senza trascinamento che apre il modulo

## 4. Frontend — Trascinamento nell'elenco del telefono

- [x] 4.1 Elenco per giorno: ogni giorno avvolto in un `cdkDropList`, `ion-item` dei lavori come `cdkDrag` con ritardo touch 400 ms, barra fissa dei 7 giorni visibile solo durante il trascinamento con un drop list per giorno; il rilascio cambia solo la data (stessa logica del 3.2, conferma per la squadra inclusa); verifica: test Vitest della pagina in modalità stretta che simula il rilascio sul gruppo di un altro giorno e su un giorno della barra e controlla `sposta` con solo `data`
- [x] 4.2 Accessibilità e tocco: `aria-description` "Trascina per spostare" sulle voci trascinabili, `-webkit-touch-callout: none` per evitare il menu contestuale; verifica: test Vitest che le voci annullate/svolte non abbiano l'attributo e che le altre lo abbiano

## 5. Verifica d'insieme

- [x] 5.1 E2E Playwright in `frontend/e2e/pianificazione.spec.ts`: su schermo largo l'Amministratore trascina un lavoro di Luca da giovedì alla cella di Anna di venerdì, vede il lavoro e l'occupazione aggiornati, tocca "Annulla" e ritrova il lavoro com'era; un lavoro di squadra spostato di giorno chiede conferma; in viewport da telefono con touch emulato sposta un lavoro su un altro giorno dalla barra dei giorni; verifica: `npx playwright test pianificazione` verde
- [x] 5.2 Suite complete: `dotnet test`, `npx vitest run`, `npx ng build` e `openspec validate drag-and-drop --strict`; verifica: tutti verdi

## Workflow follow-up

- Archiviare il change dopo la revisione (`openspec archive drag-and-drop`) e verificare il requisito aggiunto in `openspec/specs/pianificazione-lavori`.
