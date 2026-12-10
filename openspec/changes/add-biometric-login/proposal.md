# Proposal

## Why

La sessione Firebase resta aperta finché il dipendente non esce: chiunque prenda in mano
un telefono sbloccato (un collega, un familiare, un cliente in cantiere) apre l'app e vede
interventi, clienti e, per l'Amministratore, importi e tariffe. Chiedere la password a ogni
apertura sarebbe troppo scomodo per chi registra il lavoro con i guanti tra un giardino e
l'altro; l'impronta o il volto del dispositivo danno la stessa protezione in un tocco.

## What Changes

- Nuova opzione per dispositivo "Sblocco con impronta o volto" nel menu laterale, visibile
  solo se il dispositivo ha un autenticatore biometrico integrato (WebAuthn platform
  authenticator con verifica dell'utente).
- Attivandola, l'app registra sul dispositivo una credenziale WebAuthn locale legata
  all'account Firebase corrente; da quel momento, all'apertura dell'app e al ritorno dopo
  5 minuti in background, l'app mostra la schermata "App bloccata" finché l'utente non
  conferma con la biometria (o con il PIN del dispositivo, se il sistema lo propone).
- La schermata di blocco copre l'app senza perdere la navigazione (es. un intervento in
  compilazione) e funziona anche senza rete.
- Dalla schermata di blocco l'utente può sempre uscire dall'account, con lo stesso avviso
  già previsto per gli interventi non ancora inviati.
- L'opzione si disattiva dal menu; l'uscita dall'account la rimuove dal dispositivo.
- La biometria **non** sostituisce il login: il primo accesso resta con Google o email e
  password, e il backend non cambia.

## Capabilities

### New Capabilities
- `sblocco-biometrico`: blocco locale dell'app con la biometria del dispositivo sopra una
  sessione già aperta — attivazione e disattivazione per dispositivo, quando l'app si
  blocca, sblocco, alternative in caso di errore, comportamento offline.

### Modified Capabilities
- `autenticazione`: il requisito "Sessione persistente sull'app" cambia — alla riapertura
  l'app mostra direttamente la scheda iniziale solo se lo sblocco biometrico non è attivo;
  con lo sblocco attivo, la sessione resta ma serve la conferma biometrica. Il logout
  rimuove anche l'impostazione di sblocco dal dispositivo.

## Impact

- **Frontend** (`frontend/src/app`): nuovo `core/sblocco.service.ts` (WebAuthn,
  impostazione per dispositivo, stato bloccato, timer di background), nuovo componente
  schermata di blocco montato in `app.component`, voce nel menu di
  `pagine/shell/shell.page.ts`; la logica di uscita della shell diventa riusabile dalla
  schermata di blocco. Aggiornamento del sostituto e2e di `AuthService` (UID fittizio).
- **Backend, database, API**: nessuna modifica.
- **Dipendenze**: nessuna nuova libreria (Web Authentication API nativa del browser).
- **Hosting**: WebAuthn richiede HTTPS (già garantito da Firebase Hosting; `localhost` va
  bene in sviluppo). La credenziale è legata al dominio: cambiando dominio va riattivata.
- **Test**: Vitest per il servizio, Playwright con autenticatore virtuale (Chromium CDP)
  per gli scenari di blocco e sblocco.
