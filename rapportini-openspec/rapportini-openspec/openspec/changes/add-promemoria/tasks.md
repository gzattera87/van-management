## 0. Spike

- [ ] 0.1 Convivenza del service worker Angular con `firebase-messaging-sw.js` (Android Chrome e iOS PWA)

## 1. Backend

- [ ] 1.1 Entità `DispositivoNotifiche` (per Utente), colonne su `Dipendente` e `Azienda` (orario, fuso); migration `Promemoria`
- [ ] 1.2 Endpoint dispositivi e preferenze
- [ ] 1.3 Schema di autenticazione OIDC per `/internal/*`
- [ ] 1.4 Servizio invio FCM con pulizia dei token non validi
- [ ] 1.5 Esecuzione promemoria giornaliero idempotente (festività, orario, ultimo invio)
- [ ] 1.6 Notifica alla creazione di una proposta di squadra
- [ ] 1.7 Promemoria di chiusura del mese

## 2. Infrastruttura

- [ ] 2.1 Service account `scheduler-invoker` con ruolo Cloud Run Invoker
- [ ] 2.2 Job Cloud Scheduler `promemoria` e `chiusura-mese` (Europe/Rome)

## 3. Frontend

- [ ] 3.1 Richiesta del permesso dopo il primo intervento, registrazione del token
- [ ] 3.2 Guida "Aggiungi alla schermata Home" su iOS
- [ ] 3.3 Interruttore promemoria nel profilo; rimozione token al logout
- [ ] 3.4 Apertura della rotta indicata dalla notifica

## 4. Test

- [ ] 4.1 Selezione dei destinatari (interventi, assenze, preferenze, festivi, già inviato oggi)
- [ ] 4.2 `/internal/*` senza OIDC o con token Firebase → 401/403
- [ ] 4.3 Token non registrato rimosso (FCM finto)
- [ ] 4.4 Più aziende: orari e fusi diversi, utente in due aziende riceve un promemoria per azienda
