# Tasks

Nessun task di Backend: il change non tocca API, database né migration (vedi design.md).

## 1. Preparazione

- [x] 1.1 Creare e spostarsi sul branch `add-biometric-login`; verificare con `git branch --show-current`
- [x] 1.2 Controllare in `frontend/firebase.json` che nessun header `Permissions-Policy` blocchi `publickey-credentials-create`/`-get` (correggerlo se presente); verificare rileggendo il file

## 2. Frontend — servizio di sblocco

- [x] 2.1 Creare `core/sblocco.service.ts` con `disponibile`, `attivo`, `bloccato`, `attiva()`, `disattiva()`, `rimuovi()` e la chiave `sblocco-biometrico` `{ uid, credentialId }` in `localStorage` (design §1–2); verificare con Vitest: attivazione riuscita salva la chiave, annullamento non la salva, uid diverso → `attivo = false`
- [x] 2.2 Implementare `sblocca(manuale)` con `navigator.credentials.get`, controllo dell'id e del flag UV, una richiesta alla volta ed errore mostrato solo se `manuale` (design §1, §3); verificare con Vitest: esito ok, `NotAllowedError` automatico silenzioso, flag UV assente → resta bloccato
- [x] 2.3 Implementare lo stato iniziale senza lampi (bloccato subito se la chiave esiste, poi verifica su `auth.pronto`) e il blocco dopo 5 minuti in background con `visibilitychange` e `Date.now()`; verificare con Vitest (fake timers): 2 minuti → non bloccato, 10 minuti → bloccato, nessun utente → chiave rimossa
- [x] 2.4 Aggiornare il sostituto e2e `core/auth.service.e2e.ts` perché l'utente abbia `uid: 'e2e'`; verificare che `npm run build -- --configuration e2e` compili

## 3. Frontend — uscita condivisa

- [x] 3.1 Estrarre la logica di `ShellPage.esci()` in `core/uscita.service.ts` (`contaNonInviati()`, `esegui()`, che chiama anche `sblocco.rimuovi()`) e far usare il servizio alla shell mantenendo l'`ion-alert`; verificare con Vitest che `esegui()` rimuova la chiave di sblocco e che gli e2e esistenti sull'uscita (`offline.spec.ts`) passino ancora

## 4. Frontend — schermata di blocco e menu

- [x] 4.1 Creare `pagine/blocco/blocco.component.ts` (pannello fisso a tutto schermo, "App bloccata", "Sblocca", "Esci dall'account", messaggio "Sblocco non riuscito: riprova", conferma inline "N interventi non ancora inviati andranno persi" con "Annulla"/"Esci comunque"; `data-testid` su pulsanti e messaggi) con tentativo automatico all'apparire; verificare con Vitest del componente: "Annulla" lascia la schermata bloccata, "Esci comunque" chiama `UscitaService.esegui()`
- [x] 4.2 Montare il componente in `app.component.html` fuori da `ion-app` e impostare `[inert]` su `ion-app` mentre è bloccato (design §4); verificare a mano con `ionic serve` che sotto il blocco non si possa navigare con Tab e che lo stato di un intervento in compilazione resti dopo lo sblocco
- [x] 4.3 Aggiungere nel menu di `pagine/shell/shell.page.ts` l'`ion-toggle` "Sblocco con impronta o volto" (`data-testid="menu-sblocco"`), visibile solo se `disponibile()`, con ritorno a spento in caso di annullamento e toast di conferma; verificare a mano su un telefono Android reale (HTTPS) attivazione, riapertura e sblocco

## 5. Test end-to-end

- [x] 5.1 Aggiungere a Playwright un helper per l'autenticatore virtuale WebAuthn via CDP (Chromium) con `isUserVerified` configurabile; verificare che un test vuoto che lo installa passi
- [x] 5.2 Scrivere `e2e/sblocco-biometrico.spec.ts` con gli scenari: opzione assente senza autenticatore; attivazione riuscita e annullata; riapertura bloccata e sblocco; biometria rifiutata → "Sblocco non riuscito: riprova"; background 2 vs 10 minuti (`page.clock` + `visibilitychange`); modulo intervento intatto dopo lo sblocco; "Esci dall'account" con interventi in coda e "Annulla"; nuovo accesso dopo l'uscita non bloccato; disattivazione dal menu. Verificare con `npx playwright test sblocco-biometrico`
- [x] 5.3 Eseguire l'intera suite (`npm test` e `npx playwright test`) e `npm run lint`; verificare che passino senza regressioni

## 6. Documentazione

- [x] 6.1 Aggiungere al `README.md` (o alla guida utente esistente) una breve sezione su come attivare e disattivare lo sblocco con impronta o volto e sui requisiti (HTTPS, dispositivo con biometria); verificare rileggendo la sezione

## Workflow follow-up

- Archiviare il change dopo la revisione e il merge.
