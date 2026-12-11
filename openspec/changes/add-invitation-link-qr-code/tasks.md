# Tasks

## 0. Preparazione

- [x] 0.1 Creare il branch `add-invitation-link-qr-code` e spostarsi lì; verifica: `git branch --show-current` restituisce `add-invitation-link-qr-code`

## 1. Backend: modello dati e migration

- [x] 1.1 Entità `InvitoDipendente` (`IDiAzienda`, `IConAudit`, costanti `LunghezzaCodice = 32` e `Validita = 7 giorni`, metodo `Valido(adesso)`) e mapping nel `RapportiniDbContext`: FK composita `(AziendaId, DipendenteId)` con cascade, `Codice` UNIQUE, indice parziale UNIQUE su `DipendenteId` per gli inviti aperti, CHECK `CK_InvitoDipendente_Uso`, FK `UsatoDaUtenteId` e `CreatoDaId` (design §1); verifica: la soluzione compila
- [x] 1.2 Migration EF Core `AddInvitiDipendenti`; verifica: test Testcontainers che applica le migration e controlla l'unicità di `Codice`, che il secondo invito aperto per lo stesso dipendente sia rifiutato e che il CHECK sull'uso violato sia rifiutato
- [x] 1.3 Generatore del codice (24 byte di `RandomNumberGenerator` → 32 caratteri base64url), riusando quello di `TokenCalendario` se estraibile; verifica: unit test su lunghezza, alfabeto URL-safe e codici diversi su 1000 generazioni

## 2. Backend: link dell'app e rate limiting

- [x] 2.1 Estrarre in un metodo condiviso le origini CORS oggi calcolate in `Program.cs` e creare `LinkApp` (Origin ammessa → `Notifiche:UrlApp` → `https://{projectId}.web.app`, path `/invito/{codice}`) (design §5); verifica: unit test con Origin ammessa, Origin estranea e configurazione mancante
- [x] 2.2 `AddRateLimiter` con la policy `"inviti"` (10 al minuto per `sub` o IP, 429 ProblemDetails) e `UseRateLimiter` dopo l'autenticazione (design §6); verifica: test che l'undicesima chiamata a `GET /api/v1/inviti/{codice}` in un minuto riceva 429

## 3. Backend: gestione inviti (Amministratore)

- [x] 3.1 `GET`, `POST`, `DELETE /api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito` con `InvitoDto` (POST revoca prima con `ExecuteUpdate` l'invito aperto e poi crea il nuovo nella stessa transazione; 409 su dipendente collegato o disattivato; GET → 204 senza invito valido) (design §2); verifica: test per primo invito (201, `scadeIl` a +7 giorni con `FakeTimeProvider`), sostituzione (il vecchio codice dà 410), 409 collegato, 409 disattivato, DELETE → 204 e poi 404
- [x] 3.2 Revoca implicita in `Dipendenti.cs` quando il dipendente viene disattivato o ne cambia l'email (design §4); verifica: test "disattiva → il link dà 410" e "cambio email → il link dà 410"
- [x] 3.3 Test di isolamento e permessi: Operatore sui tre endpoint → 403, Amministratore di A con l'Id di un dipendente di B → 404, utente non dipendente di A → 404

## 4. Backend: anteprima e accettazione

- [x] 4.1 `GET /api/v1/inviti/{codice}` con `AnteprimaInvitoDto` (query con `IgnoreQueryFilters`, condizione di validità completa con dipendente attivo e non collegato e azienda attiva; 410 uniforme anche per codice inesistente); verifica: test sui campi restituiti, sull'assenza di tariffe ed email nel JSON e sui 410 per invito scaduto, revocato, usato e inesistente
- [x] 4.2 `POST /api/v1/inviti/{codice}/accetta` con transazione e aggiornamenti condizionati (design §3): controlli 409 senza consumare l'invito, poi `UsatoIl`/`UsatoDaUtenteId`, `Dipendente.UtenteId` ed `Email` dell'account, infine `CacheAccessi.InvalidaAzienda`; verifica: test con un'email diversa (dipendente collegato, email aggiornata, ruolo e CostoOrario invariati, `/me` elenca l'azienda), 409 per un account già dipendente dell'azienda, 409 per un'email già usata, entrambi con invito ancora valido dopo il 409
- [x] 4.3 Test di concorrenza: due utenti accettano lo stesso invito in parallelo (`Task.WhenAll`); verifica: un solo 200, l'altro 410, un solo collegamento
- [x] 4.4 Test di accesso immediato e di login successivo: dopo l'accettazione `GET /api/v1/aziende/{id}/...` risponde 200 senza nuovo token; al login successivo `UtenteMiddleware` non cambia il collegamento

## 5. Frontend: invito nella scheda dipendente

- [x] 5.1 Aggiungere la dipendenza `qrcode` (e `@types/qrcode`) a `frontend/package.json`; verifica: `npm install` e `npm run build` riusciti
- [x] 5.2 Modelli `Invito` e `AnteprimaInvito` in `core/modelli.ts` e metodi `invito`, `generaInvito`, `revocaInvito`, `anteprimaInvito`, `accettaInvito` nel service delle anagrafiche; verifica: spec Vitest con `HttpTestingController` su URL e metodi, e sul 204 mappato a `null`
- [x] 5.3 Componente `InvitoDipendente` (QR SVG come `data:` URL, link, "Valido fino al", Condividi con fallback su Copia e toast "Link copiato", Copia link, Nuovo invito, Revoca invito, pulsanti disabilitati offline con "Serve la connessione per creare l'invito") inserito in `ModaleDipendente` per i dipendenti attivi non collegati; verifica: spec Vitest su invito esistente mostrato senza POST, generazione al tocco, fallback alla copia senza `navigator.share`, revoca e stato offline

## 6. Frontend: apertura e accettazione del link

- [x] 6.1 `core/invito-in-sospeso.ts` (salva e prende il codice con Preferences) e controllo in `authGuard` che reindirizza a `/invito/{codice}` prima del redirect a `/non-abilitato`; verifica: spec Vitest sul guard con e senza codice in sospeso e con utente senza aziende
- [x] 6.2 `InvitoPage` sulla rotta `invito/:codice` fuori dalla shell (senza sessione salva il codice e va a `/login`; attesa dello sblocco biometrico; anteprima "<invitante> ti invita in <azienda> come <dipendente>"; Accetta → ricarica `/me`, imposta l'azienda e va alla scheda iniziale; "Non sono io"; stato 410 "Invito non più valido: chiedi un nuovo link all'amministratore"; `giaCollegato` → "Apri"); verifica: spec Vitest per ciascuno stato
- [x] 6.3 Testo sull'invito nella `NonAbilitatoPage` e controllo che `/invito/**` sia servito da `index.html` (`ngsw-config.json`, rewrite di Firebase Hosting); verifica: spec Vitest sul testo e ricarica diretta di `/invito/abc` in `ng serve` senza 404

## 7. Verifica integrata

- [x] 7.1 E2E Playwright `e2e/inviti.spec.ts`: l'Amministratore crea un dipendente, apre "Invita con link o QR", legge il link; un secondo utente con un'email diversa apre il link senza sessione, accede, accetta e arriva su "Oggi"; riaprendo il link compare "Invito non più valido"; verifica: `npx playwright test e2e/inviti.spec.ts` verde
- [ ] 7.2 Suite complete: `dotnet test` nel backend, `npm test` e `npm run lint` nel frontend; verifica: tutto verde
- [ ] 7.3 Prova manuale su telefono: inquadrare il QR mostrato sul PC con la fotocamera e verificare che apra la pagina dell'invito della PWA

## Workflow follow-up

- Archiviare il change dopo la review, come per i change precedenti (`openspec archive add-invitation-link-qr-code`).
