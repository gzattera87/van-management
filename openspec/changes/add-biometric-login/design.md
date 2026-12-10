# Design

## Context

- L'accesso è gestito da Firebase Authentication nel browser (`core/auth.service.ts`): la
  sessione è persistita da Firebase in IndexedDB e `authGuard` la riusa a ogni apertura,
  anche offline (profilo `/me` in `localStorage`, dati in `DbLocaleService`).
- L'app è oggi solo PWA: Capacitor è nelle dipendenze ma non esistono i progetti
  Android/iOS. Qualunque soluzione deve quindi funzionare nel browser (Chrome Android,
  Safari iOS in modalità standalone, browser desktop).
- L'uscita (`ShellPage.esci()`) avvisa se ci sono interventi in coda, ferma la
  sincronizzazione, rimuove il dispositivo dalle notifiche, chiude Firebase e svuota
  cache e code locali.
- Il backend non è coinvolto: nessuna tabella, colonna, indice o endpoint nuovo o
  modificato, nessun importo toccato.

## Goals / Non-Goals

**Goals:**
- Blocco locale dell'interfaccia sopra la sessione esistente, sbloccabile con la
  biometria del dispositivo, anche senza rete.
- Nessuna perdita di stato della pagina (modulo intervento in compilazione) durante il
  blocco.
- Nessuna dipendenza nuova e nessun costo di infrastruttura.

**Non-Goals:**
- Login senza password (passkey verificate dal server con custom token Firebase): scartato
  in fase di proposta; resta possibile in un change futuro riusando la stessa UI.
- Protezione da chi ha accesso agli strumenti di sviluppo del browser o al filesystem del
  dispositivo: il blocco protegge da chi prende in mano un telefono sbloccato.
- Biometria nativa Capacitor (`BiometricPrompt`/`LocalAuthentication`): da valutare
  quando esisteranno le build native, dietro la stessa interfaccia del servizio.
- Cifratura dei dati locali (IndexedDB/localStorage).

## Decisions

### 1. WebAuthn come verifica locale dell'utente
Si usa la Web Authentication API con un **platform authenticator** e
`userVerification: 'required'`: è l'unico modo standard, in una PWA, per chiedere
impronta/volto (o il PIN del dispositivo come ripiego offerto dal sistema).

- Disponibilità: `window.isSecureContext &&
  PublicKeyCredential?.isUserVerifyingPlatformAuthenticatorAvailable()`.
- Attivazione — `navigator.credentials.create({ publicKey })` con:
  `rp: { name: 'Rapportini' }` (rp id = dominio corrente, implicito),
  `user: { id: 16 byte casuali, name: email, displayName: nome }` (nessun dato
  personale nello user handle), `challenge: 32 byte casuali`,
  `pubKeyCredParams: [ES256 (-7), RS256 (-257)]`,
  `authenticatorSelection: { authenticatorAttachment: 'platform',
  userVerification: 'required', residentKey: 'discouraged' }`,
  `attestation: 'none'`, `timeout: 60000`.
- Sblocco — `navigator.credentials.get({ publicKey: { challenge: 32 byte casuali,
  allowCredentials: [{ type: 'public-key', id }], userVerification: 'required',
  timeout: 60000 } })`. Esito positivo se la promessa si risolve, l'id restituito
  coincide con quello salvato e nei `authenticatorData` il flag UV (bit 2 del byte 32)
  è acceso.
- La firma **non** viene verificata: senza server non aggiungerebbe sicurezza (chi può
  manipolare il JavaScript della pagina può comunque saltare il blocco), e così lo
  sblocco funziona offline.

*Alternative:* PIN applicativo a 4 cifre (più lento con i guanti, va memorizzato e
gestito il reset); passkey verificate dal backend (nuove tabelle, endpoint, Firebase
Admin SDK, non funziona offline) — scartate.

### 2. Impostazione per dispositivo in `localStorage`
Chiave `sblocco-biometrico` con JSON `{ uid: string, credentialId: string /* base64url */ }`.
Lo sblocco è attivo solo se `uid` coincide con `auth.utente()?.uid`: un altro account
sullo stesso dispositivo non è bloccato. La chiave viene rimossa alla disattivazione e
all'uscita. Niente sul server: è una preferenza del dispositivo, non del dipendente.

*Alternativa:* `@capacitor/preferences` — inutile finché l'app è solo PWA e la lettura
sincrona di `localStorage` serve al punto 3.

### 3. `SbloccoService` (frontend, `core/sblocco.service.ts`)
Signal `disponibile`, `attivo`, `bloccato`; metodi `attiva()`, `disattiva()`,
`sblocca(manuale: boolean)`, `rimuovi()`.

- **Avvio senza lampi di contenuto:** nel costruttore, se la chiave esiste,
  `bloccato = true` subito (lettura sincrona). Dopo `auth.pronto`: nessun utente → si
  rimuove la chiave e si sblocca (seguirà il login); uid diverso → si sblocca.
- **Background:** su `visibilitychange` → `hidden` si registra `Date.now()`; su
  `visible`, se sono passati almeno `BLOCCO_DOPO_MS = 5 * 60_000`, `bloccato = true`.
  `Date.now()` rende il comportamento controllabile con `page.clock` di Playwright.
- **Richiesta automatica:** all'apparire della schermata si tenta `sblocca(false)`;
  Safari iOS può rifiutarla senza un gesto dell'utente (`NotAllowedError`): in quel caso
  si mostra solo il pulsante "Sblocca", senza messaggio d'errore. Il messaggio "Sblocco
  non riuscito: riprova" compare solo dopo un tentativo manuale. Una sola richiesta alla
  volta (flag in corso).

### 4. Schermata di blocco fuori da `ion-app`
`app.component.html` diventa `<ion-app [inert]="sblocco.bloccato()">…</ion-app>` seguito
da `@if (sblocco.bloccato()) { <app-blocco /> }`. Il componente `BloccoComponent`
(`pagine/blocco/blocco.component.ts`) è un pannello `position: fixed; inset: 0;
z-index: 100000` con logo, "App bloccata", pulsanti "Sblocca" ed "Esci dall'account".

- `inert` su `ion-app` toglie focus, tastiera e lettori di schermo a tutto ciò che sta
  sotto, compresi menu e overlay Ionic già aperti (che vivono dentro `ion-app`).
- Il router non cambia rotta: la pagina sotto resta viva con il suo stato.
- La conferma di uscita con interventi in coda è mostrata **dentro** il pannello (non
  con `AlertController`, che finirebbe sotto `ion-app` inerte).

*Alternativa:* rotta `/sblocco` con guard — perderebbe il modulo in compilazione;
`ModalController` — non copre gli overlay aperti prima e lampeggia all'avvio.

### 5. Uscita condivisa: `UscitaService`
La logica di `ShellPage.esci()` si sposta in `core/uscita.service.ts`:
`contaNonInviati(): Promise<number>` e `esegui(): Promise<void>` (ferma la
sincronizzazione, svuota coda e cache, rimuove il dispositivo dalle notifiche, chiama
`sblocco.rimuovi()`, chiude Firebase, imposta l'azienda a null, naviga a `/login`).
La shell mantiene il suo `ion-alert`; la schermata di blocco la sua conferma inline.
`rimuoviDispositivo()` richiede il token: se fallisce (offline) l'uscita prosegue, come oggi.

### 6. Voce nel menu
In `shell.page.ts`, sotto "Esci" e fuori dal blocco promemoria (vale per tutti i ruoli):
`ion-toggle` "Sblocco con impronta o volto" (`data-testid="menu-sblocco"`), visibile se
`disponibile()`. Accendere chiama `attiva()`; se fallisce il toggle torna spento. Toast
di conferma "Sblocco con impronta attivo su questo dispositivo".

### 7. Test
- Vitest: `SbloccoService` con `navigator.credentials` e `PublicKeyCredential` simulati
  (attivazione, annullamento, uid diverso, timer di background, flag UV assente).
- Playwright (Chromium): autenticatore virtuale via CDP
  (`WebAuthn.enable`, `WebAuthn.addVirtualAuthenticator` con `transport: 'internal'`,
  `hasUserVerification: true`, `isUserVerified: true`); `setUserVerified(false)` per il
  fallimento; `page.clock` + `visibilitychange` simulato per il background. Il sostituto
  e2e di `AuthService` espone un utente con `uid: 'e2e'`.

## Risks / Trade-offs

- [Il blocco è aggirabile da chi controlla il browser (devtools, USB debugging)] →
  Dichiarato nei Non-Goals; protegge dall'uso occasionale di un telefono sbloccato, che è
  il caso reale. I dati restano comunque protetti lato server dal JWT.
- [Safari iOS può rifiutare la richiesta automatica senza gesto] → Pulsante "Sblocca"
  sempre visibile, nessun errore mostrato sul tentativo automatico.
- [La credenziale è legata al dominio: cambio di dominio o di hosting la invalida] →
  Lo sblocco fallisce e l'utente usa "Esci dall'account" e riattiva l'opzione.
- [Impronte rimosse o sensore guasto: WebAuthn non distingue "annullato" da "credenziale
  sparita"] → Il sistema propone di solito il PIN del dispositivo; altrimenti "Esci
  dall'account" resta sempre disponibile.
- [Uscire dalla schermata di blocco offline perde gli interventi in coda] → Conferma
  esplicita con il numero di interventi, come già avviene dal menu.
- [Sincronizzazione e notifiche continuano dietro il blocco] → Voluto: la coda offline
  si svuota anche se l'utente non sblocca; nessun dato è visibile finché è bloccato.
- [Il gestore di password del browser può proporre la credenziale come passkey] →
  `residentKey: 'discouraged'` e `allowCredentials` esplicito riducono la comparsa nei
  menu di autocompilazione.

## Migration Plan

Solo frontend: si rilascia con il normale deploy su Firebase Hosting. L'opzione è spenta
per tutti finché il singolo utente non la attiva. Rollback: ridistribuire la versione
precedente; la chiave `sblocco-biometrico` rimasta in `localStorage` viene ignorata.
Verificare che `firebase.json` non imposti un `Permissions-Policy` che escluda
`publickey-credentials-create`/`-get`.
