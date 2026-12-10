## Why

Il rapportino si dimentica soprattutto a fine giornata, quando si è stanchi.
Un promemoria sul telefono, solo a chi non ha ancora registrato nulla, è il modo
più economico per avere dati completi a fine mese. Anche l'amministratore va
ricordato di chiudere il mese.

## What Changes

- Notifiche push (Firebase Cloud Messaging) sulla PWA installata.
- **Promemoria giornaliero** nei giorni lavorativi all'orario impostato (default
  18:30) ai dipendenti con RegistraOre che in quella data non hanno né interventi
  né assenze. Tocco sulla notifica → modulo nuovo intervento.
- **Proposta di squadra ricevuta**: notifica immediata al destinatario.
- **Promemoria di chiusura** all'amministratore il giorno 3 del mese se il mese
  precedente non è chiuso.
- Ogni dipendente può disattivare i promemoria dal proprio profilo; l'amministratore
  imposta l'orario.

## Capabilities

### New Capabilities
- `promemoria`: registrazione dei dispositivi, invio delle notifiche, preferenze.

### Modified Capabilities
Nessuna.

## Impact
- Migration: tabella `DispositivoNotifiche`, colonne su `Dipendente` e `Azienda`.
- GCP: Cloud Scheduler (un job ogni 15 minuti nei giorni feriali) che chiama un
  endpoint interno autenticato con OIDC; Firebase Admin SDK nel backend.
- iOS: le notifiche web funzionano solo con la PWA aggiunta alla schermata Home.
