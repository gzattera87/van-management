# Proposal

## Why

Oggi un dipendente entra nell'app solo se accede con **esattamente** l'email che l'Amministratore ha scritto nella sua scheda. Spesso non funziona: il dipendente usa un altro account Google, l'email è scritta male, oppure non sa nemmeno dove scaricare l'app, e finisce su "Il tuo account non è abilitato". Serve un modo semplice e sicuro, come nell'app "gestione-casa", per far entrare una persona già censita: un link di invito da mandare su WhatsApp e un QR code da far inquadrare col telefono sul momento, ad esempio in magazzino.

## What Changes

- L'Amministratore può generare, dalla scheda di un dipendente attivo non ancora collegato, un **invito personale**: un link `https://<app>/invito/<codice>` con un codice casuale non indovinabile, valido 7 giorni e usabile una sola volta.
- L'app mostra l'invito con il **QR code** del link (generato sul dispositivo, nessun servizio esterno), e i pulsanti "Condividi" (condivisione di sistema) e "Copia link". Si può revocare l'invito o generarne uno nuovo, che sostituisce il precedente.
- Chi apre il link (o inquadra il QR) vede l'azienda, il nome del dipendente a cui è destinato e chi l'ha invitato; se non ha la sessione passa da login o registrazione e poi torna all'invito. Accettando, il suo account viene **collegato a quel dipendente anche se l'email è diversa**: ruolo, tariffe e RegistraOre restano quelli impostati dall'Amministratore. L'email del dipendente diventa quella dell'account.
- Link scaduti, revocati o già usati rispondono "Invito non più valido" (410). Disattivare il dipendente o cambiarne l'email revoca l'invito attivo.
- La pagina "Account non abilitato" suggerisce di aprire il link o inquadrare il QR ricevuto dall'Amministratore.

## Capabilities

### New Capabilities
- `inviti-dipendenti`: generazione, condivisione (link e QR code), revoca e accettazione dell'invito personale che collega un account a un dipendente già censito.

### Modified Capabilities
- `autenticazione`: il requisito "Account utente e collegamento ai dipendenti" prevede anche il collegamento tramite invito accettato, oltre a quello per email; il caso "Account non censito" indica l'invito come via per entrare.

## Impact

- **Database**: nuova tabella `InvitiDipendenti` (con `AziendaId`, FK composita verso `Dipendente`, `Codice` UNIQUE) e relativa migration.
- **API**: nuovi endpoint sotto `/api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito` (GET, POST, DELETE) e i pubblici-autenticati `/api/v1/inviti/{codice}` (GET anteprima, POST `/accetta`) fuori dal gruppo azienda, con rate limiting. Modifiche a `Dipendenti.cs` (disattivazione e cambio email revocano l'invito).
- **Frontend**: nuova rotta `/invito/:codice` fuori dalla shell, invito in sospeso salvato con `@capacitor/preferences` e ripreso dall'`authGuard`, sezione "Invito" nella scheda dipendente (QR, Condividi, Copia, Revoca), testo nella pagina "non-abilitato".
- **Dipendenze**: nuova dipendenza npm `qrcode` (MIT) per disegnare il QR sul dispositivo.
- **Configurazione**: indirizzo dell'app per costruire il link (Origin ammessa oppure `Notifiche:UrlApp`, poi `https://{progetto}.web.app`).
