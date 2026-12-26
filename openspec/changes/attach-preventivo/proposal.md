# Proposal

## Why

Il pulsante "Scrivi email" di un preventivo apre un link `mailto:`, che non può portare allegati, mentre il testo precompilato dice "in allegato il preventivo". Il cliente rischia così di ricevere un'email senza il PDF. Una bozza da scaricare (`.eml`) non risolve: chi usa la posta dal browser non può aprirla.

## What Changes

- L'app spedisce il preventivo via SMTP, con il PDF conservato in allegato.
- "Scrivi email" apre una finestra con destinatario, oggetto e testo modificabili; nulla parte senza "Invia".
- Nuova sezione "Posta" nelle Impostazioni (solo Amministratore): provider (Gmail o Microsoft 365), server, porta, utente, password, mittente, CCN ed email di prova.
- La password è salvata cifrata e non viene più mostrata.
- Ogni invio resta registrato sul preventivo: quando, a chi, con quale oggetto e da chi.
- Il `mailto:` del preventivo sparisce; "Scarica PDF" resta.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `preventivi`: invio per email dall'app e storico degli invii.
- `impostazioni-azienda`: configurazione della posta in uscita.

## Impact

- Backend: nuovi endpoint per impostazioni di posta e invio; dipendenza nuova MailKit (MIT).
- Database: tabelle `ImpostazioniPosta` e `InvioPreventivo`, con migration.
- Frontend: Impostazioni, azioni e scheda del preventivo.
- Deploy: nuovo segreto in Secret Manager per la chiave di cifratura.
- Solo preventivi: fatture e scadenzario non cambiano.
- Limite noto: con Microsoft 365 l'SMTP con password è in dismissione (vedi design.md). L'uso previsto oggi è Gmail.
