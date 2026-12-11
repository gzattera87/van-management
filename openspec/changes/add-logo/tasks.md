# Tasks

## 0. Preparazione

- [x] 0.1 Creare e spostarsi sul branch `add-logo`; verifica: `git branch --show-current` restituisce `add-logo`

## 1. Backend — Modello dati e migration

- [x] 1.1 Entità `LogoAzienda` in `Rapportini.Domain/Entita` (`IDiAzienda`, audit con CreatoDaId/ModificatoDaId) e `DbSet LoghiAzienda` con mapping del design D1 (indice UNIQUE su `AziendaId`, FK cascade, check su dimensione e tipo, `varchar(20)`/`varchar(32)`); verifica: la soluzione compila
- [x] 1.2 Migration EF Core `AddLoghiAzienda`; verifica: test Testcontainers `MigrazioneLoghiAziendaTests.cs` che applica le migration, inserisce un logo e controlla che un secondo logo per la stessa azienda violi l'UNIQUE e che un contenuto vuoto o un tipo `image/svg+xml` violino i check

## 2. Backend — Endpoint del logo

- [x] 2.1 Riconoscimento del formato per firma (PNG, JPEG, WebP) e calcolo della `Versione` (SHA-256 troncato a 32 caratteri) come funzioni pure; verifica: unit test xUnit con byte PNG/JPEG/WebP validi, SVG, PDF, testo rinominato e array vuoto
- [x] 2.2 `PUT /admin/impostazioni/logo` (multipart, `DisableAntiforgery`, `RequestSizeLimit`, upsert, messaggi del design D3) e `DELETE /admin/impostazioni/logo` (204 anche senza logo) in `Funzionalita/Impostazioni.cs`; verifica: test Testcontainers in `LogoAziendaTests.cs` su primo caricamento, sostituzione (versione cambiata), stesso file (versione invariata), SVG/PDF/testo → 400 con `errors.file`, 600 KB → 400, rimozione e rimozione senza logo → 204
- [x] 2.3 `GET /aziende/{aziendaId}/logo` con `Content-Type`, `ETag`, `Cache-Control: private, no-cache`, `nosniff`, 304 su `If-None-Match` e 404 se assente, registrato in `Program.cs`; verifica: test Testcontainers su 200 per un Operatore, 304 con ETag corrente, 404 senza logo
- [x] 2.4 `AziendaMe.LogoVersione` in `Funzionalita/Me.cs` (solo la versione, nessun byte); verifica: test API su utente di due aziende, una con logo e una senza (`logoVersione` valorizzata / null)
- [x] 2.5 Test di isolamento e permessi: Operatore su `PUT` e `DELETE` → 403 e logo invariato, utente non Dipendente su `PUT` e `GET` → 404 anche se l'azienda ha un logo, logo caricato da A non visibile da B (B → 404 / `logoVersione` null); verifica: `dotnet test` verde

## 3. Frontend — Servizio e componente del logo

- [x] 3.1 Campo `logoVersione: string | null` in `AziendaMe` (`core/modelli.ts`) e `LogoAziendaService` (`core/logo-azienda.service.ts`) con download come blob, data URL, cache in memoria e in `Preferences` per versione, fallback alla copia locale in errore e `invalida()` (design D6); verifica: test Vitest con `HttpTestingController` su versione null (nessuna richiesta), cache per stessa versione (una sola richiesta), nuova versione (nuovo download), errore con e senza copia locale
- [x] 3.2 Componente `app-logo-azienda` (`pagine/shell/logo-azienda.component.ts`) con segnaposto `icons/icon.svg`, `alt`, dimensioni del design D7, `data-testid="logo-azienda"` e `data-logo`; verifica: test Vitest su logo dell'azienda, segnaposto con versione null e segnaposto dopo evento `error` dell'immagine

## 4. Frontend — Intestazione e impostazioni

- [x] 4.1 Logo nella toolbar della shell (`pagine/shell/shell.page.ts`) accanto a `ion-title` e al selettore, con `nome-azienda` che contiene solo il testo; verifica: test Vitest in `shell.page.spec.ts` su azienda con logo, senza logo e cambio azienda (il logo segue l'azienda corrente)
- [x] 4.2 Metodi `caricaLogo(file: Blob)` e `rimuoviLogo()` in `AnagraficheService`; verifica: test Vitest su URL, metodo e `FormData` con campo `file`
- [x] 4.3 Sezione "Logo" in `pagine/impostazioni/impostazioni.page.ts`: anteprima (stesso componente), "Carica logo" con `accept` PNG/JPEG/WebP e ridimensionamento a 256 px su canvas (design D5), "Rimuovi logo" con conferma, toast di esito, messaggio di errore dal ProblemDetails, poi `invalida()` e `SessioneService.carica()` (design D8); verifica: test Vitest su upload riuscito (anteprima e `/me` ricaricato), 400 mostrato all'utente, rimozione confermata e annullata

## 5. Integrazione

- [x] 5.1 Test e2e Playwright `frontend/e2e/logo-azienda.spec.ts`: l'Amministratore carica un PNG dalle impostazioni e l'intestazione mostra `data-logo="azienda"` accanto a "Verde srl"; dopo "Rimuovi logo" torna `data-logo="app"`; un Operatore della stessa azienda vede il logo; verifica: `npx playwright test logo-azienda` verde e gli e2e esistenti su `nome-azienda` ancora verdi
- [x] 5.2 Verifica completa: `dotnet test`, `npm test` e `npm run build` del frontend senza errori; `openspec validate add-logo --strict` senza errori

## Workflow follow-up

- Aprire la PR del branch `add-logo` e, dopo il merge, archiviare il change con `openspec archive add-logo`.
