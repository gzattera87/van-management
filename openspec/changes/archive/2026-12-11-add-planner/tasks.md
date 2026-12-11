# Tasks

## 0. Preparazione

- [x] 0.1 Creare e spostarsi sul branch `add-planner`; verifica: `git branch --show-current` restituisce `add-planner`

## 1. Backend — Modello dati e migration

- [x] 1.1 Entità `LavoroPianificato`, `AssegnazioneLavoro`, `AttivitaPrevista`, enum `StatoLavoroPianificato` e colonna `Dipendente.TokenCalendario`, mapping nel `RapportiniDbContext` con FK composite, check e indici del design D1; verifica: la soluzione compila
- [x] 1.2 Migration EF Core `AddPianificazione` (tre tabelle + colonna, nessun backfill); verifica: test Testcontainers che applica tutte le migration e controlla tabelle, vincolo UNIQUE (LavoroPianificatoId, DipendenteId) e `SET NULL` sull'intervento eliminato
- [x] 1.3 Estendere `VerificaUtilizzoInterventi` ai lavori pianificati (cliente, indirizzo, tipo attività, dipendente); verifica: test "cliente con soli lavori pianificati → `{ disattivato: true }`"

## 2. Backend — Pianificazione (Amministratore)

- [x] 2.1 `LavoroPianificatoRequest` e validatore FluentValidation (dipendenti attivi con RegistraOre senza duplicati, cliente/indirizzo/attività della stessa azienda, minuti multipli del passo, somma <= 24 h, note <= 1000); verifica: test di validazione per ogni regola (400)
- [x] 2.2 Endpoint `GET` (elenco con filtri e intervallo max 62 giorni, dettaglio) e `POST` sotto `/admin/lavori-pianificati` con calcolo dello stato per assegnazione (D2, incluso `Assente`); verifica: test su stati Da fare / Svolto / Non svolto / Assente
- [x] 2.3 `PUT` con incremento di `Sequenza`, 409 su lavoro annullato e su rimozione di un dipendente che ha già svolto; verifica: test di spostamento, rimozione e 409
- [x] 2.4 `POST /{id}/duplica`, `POST /{id}/annulla`, `DELETE /{id}` (409 se ci sono interventi collegati); verifica: test per ciascuno
- [x] 2.5 Test di isolamento e permessi: utente non dipendente → 404, riferimenti di un'altra azienda → 400, Operatore su `/admin/lavori-pianificati` → 403

## 3. Backend — Agenda e collegamento all'intervento

- [x] 3.1 `GET /aziende/{aziendaId}/agenda` (solo le proprie assegnazioni su lavori Pianificato, default oggi..oggi+14, colleghi per nome, nessun importo); verifica: test su visibilità, esclusione degli annullati e assenza di campi di prezzo nel JSON
- [x] 3.2 Campo `LavoroPianificatoId` in `InterventoRequest`, gestito solo in creazione (operatore e admin) nella transazione di `SalvaAsync` (D3); verifica: test di collegamento riuscito, 400 su lavoro non assegnato, 409 su lavoro già registrato, ritorno a Da fare dopo l'eliminazione dell'intervento, idempotenza con `ChiaveClient`

## 4. Backend — Calendario iCalendar

- [x] 4.1 `ScrittoreICalendar` in `Rapportini.Domain/Calendario` (escaping, folding a 75 ottetti, CRLF, eventi con ora in UTC dal fuso dell'azienda, giornata intera, VALARM, UID e SEQUENCE); verifica: unit test xUnit su output atteso, folding con caratteri accentati e cambio d'ora legale
- [x] 4.2 `GET /calendario` e `POST /calendario/rigenera` (token da 32 byte base64url, URL da `Calendario:UrlBase` con fallback, `webcalUrl`, `googleUrl`); `DELETE /admin/dipendenti/{id}/calendario`; verifica: test su creazione alla prima richiesta, link solo proprio, rigenerazione e revoca
- [x] 4.3 Endpoint anonimo `GET /calendario/{token}.ics` fuori da `/api/v1` (lookup con `IgnoreQueryFilters`, dipendente e azienda attivi, finestra −30/+90 giorni, header `text/calendar` e `Cache-Control`); verifica: test su token inesistente/rigenerato/dipendente disattivato → 404, lavoro annullato assente dal feed, nessun importo
- [x] 4.4 `GET /agenda/{lavoroId}/ics` con `Content-Disposition`; verifica: test su 200 con stesso UID del feed e 404 per lavoro altrui o annullato
- [x] 4.5 Aggiungere `Calendario__UrlBase` al workflow di deploy Cloud Run e documentarlo in `docs/setup-firebase-gcp.md`; verifica: la variabile compare nel workflow e nella documentazione

## 5. Backend — Notifiche

- [x] 5.1 `NotificheLavori` con calcolo della differenza prima/dopo (assegnato, spostato, annullato/tolto) e testi in `TestiNotifiche`, inviate dopo il commit solo per lavori di oggi o futuri (D6); verifica: test con `IClientFcm` finto su destinatari e testi per ogni caso, nessuna notifica per sole note o date passate, salvataggio riuscito con FCM in errore

## 6. Frontend — Pianificazione (Amministratore)

- [x] 6.1 `pianificazione.service` (elenco, crea, modifica, duplica, annulla, elimina, revoca link) con test Vitest
- [x] 6.2 Pagina `pianificazione` (rotta con `soloAmministratore`): selettore settimana, griglia dipendenti × giorni su schermo largo, elenco per giorno su telefono, chip di stato; verifica: test Vitest del raggruppamento per giorno/dipendente
- [x] 6.3 Modale `lavoro-pianificato` che riusa selettore cliente/indirizzo e scelte rapide di attività e durate; azioni Duplica, Annulla, Elimina con conferma; verifica: test Vitest su validazione del modulo e request inviata
- [x] 6.4 Scheda "Pianificazione" nella shell per l'Amministratore (anche con RegistraOre = false); verifica: aggiornare `shell.page.spec.ts` e `guards.spec.ts`

## 7. Frontend — Agenda del dipendente e calendario

- [x] 7.1 `agenda.service` con cache per azienda in `db-locale` e ora dei dati; verifica: test Vitest su lettura dalla cache senza rete
- [x] 7.2 Sezioni "Lavori pianificati" e "Prossimi lavori" nella scheda Oggi con "Registra" e "Aggiungi al calendario" (download con `core/file.ts`); verifica: test Vitest della pagina Oggi con agenda
- [x] 7.3 Precompilazione del modulo di intervento da `oggi/nuovo?lavoro={id}` e invio di `lavoroPianificatoId`, conservato dalla coda offline; verifica: test Vitest del modulo e di `coda.service`
- [x] 7.4 "Collega al calendario" nel profilo (Iscriviti webcal, Google Calendar, Copia link, Rigenera con conferma, istruzioni su aggiornamento e avvisi); verifica: test Vitest delle azioni
- [x] 7.5 Apertura dell'agenda alla data del lavoro dalla notifica push; verifica: test Vitest dell'instradamento del link

## 8. Test di integrazione

- [x] 8.1 E2E Playwright: l'Amministratore pianifica un lavoro per Luca e Marco, Luca lo vede in Oggi, tocca "Registra", salva e la Pianificazione lo mostra Svolto per Luca e Da fare per Marco
- [x] 8.2 `dotnet test`, `npm test` e `openspec validate add-planner --strict` passano

## Workflow follow-up

- Aprire la PR del branch `add-planner` e, dopo il merge, archiviare il change con `openspec archive add-planner`.
