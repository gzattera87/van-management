# impostazioni-azienda Specification

## Purpose
Dati dell'azienda usati nei documenti, parametri generali e logo.

## Requirements

### Requirement: Dati dell'azienda
L'Amministratore MUST poter impostare ragione sociale, partita IVA, codice fiscale, sede,
telefono, email, PEC, IBAN e note a piè di pagina, usati nei documenti in PDF.

#### Scenario: Dati nei documenti
- **WHEN** l'Amministratore salva sede, telefono e IBAN
- **THEN** i documenti generati da quel momento li riportano

#### Scenario: IBAN non valido
- **WHEN** l'Amministratore salva un IBAN con cifre di controllo errate
- **THEN** il sistema risponde 400 sul campo `iban`

#### Scenario: Dati indipendenti per azienda
- **WHEN** l'azienda A cambia la propria sede
- **THEN** i dati dell'azienda B restano invariati

#### Scenario: Ufficio che legge le impostazioni
- **WHEN** un utente Ufficio chiama `GET /api/v1/aziende/{aziendaId}/admin/impostazioni`
- **THEN** il sistema risponde 403

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda legge o salva le impostazioni
- **THEN** il sistema risponde 404

### Requirement: Arrotondamento delle durate
L'Amministratore MUST poter scegliere il passo delle durate tra 5, 10, 15 e 30 minuti
(predefinito 15).

#### Scenario: Passo non ammesso
- **WHEN** l'Amministratore imposta un passo di 7 minuti
- **THEN** il sistema risponde 400

### Requirement: Caricamento del logo dell'azienda
L'Amministratore MUST poter caricare dalle impostazioni il logo della propria azienda. Il sistema SHALL accettare
solo immagini PNG, JPEG o WebP di al massimo 512 KB, riconosciute dal contenuto del file e non dal nome. Un nuovo
caricamento SHALL sostituire il logo precedente e cambiarne la versione.

#### Scenario: Primo caricamento
- **WHEN** l'Amministratore carica un PNG di 40 KB
- **THEN** il sistema salva il logo, risponde con la nuova versione e le impostazioni mostrano l'anteprima del logo

#### Scenario: Sostituzione del logo
- **GIVEN** l'azienda ha già un logo
- **WHEN** l'Amministratore carica un JPEG diverso
- **THEN** il logo precedente è sostituito e la versione del logo cambia

#### Scenario: Formato non ammesso
- **WHEN** l'Amministratore carica un file SVG, un PDF o un file di testo rinominato in `.png`
- **THEN** il sistema risponde 400 con il messaggio "Formati ammessi: PNG, JPEG, WebP" e il logo resta invariato

#### Scenario: File troppo grande
- **WHEN** l'Amministratore carica un'immagine di 600 KB
- **THEN** il sistema risponde 400 con il messaggio "Il logo può pesare al massimo 512 KB"

#### Scenario: Logo indipendente per azienda
- **WHEN** l'Amministratore dell'azienda A carica un logo
- **THEN** l'azienda B mantiene il proprio logo, o nessun logo se non l'aveva

#### Scenario: Operatore che carica il logo
- **WHEN** un Operatore chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni/logo`
- **THEN** il sistema risponde 403

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni/logo`
- **THEN** il sistema risponde 404

### Requirement: Rimozione del logo dell'azienda
L'Amministratore MUST poter rimuovere il logo dell'azienda; dopo la rimozione l'app SHALL tornare a mostrare il
logo dell'app.

#### Scenario: Rimozione
- **GIVEN** l'azienda ha un logo
- **WHEN** l'Amministratore sceglie "Rimuovi logo" e conferma
- **THEN** il sistema risponde 204, la versione del logo diventa null e l'intestazione mostra il logo dell'app

#### Scenario: Rimozione senza logo
- **WHEN** l'Amministratore rimuove il logo di un'azienda che non lo ha
- **THEN** il sistema risponde 204 e nulla cambia

#### Scenario: Operatore che rimuove il logo
- **WHEN** un Operatore chiama `DELETE /api/v1/aziende/{aziendaId}/admin/impostazioni/logo`
- **THEN** il sistema risponde 403 e il logo resta invariato

### Requirement: Lettura del logo dell'azienda
Ogni Dipendente attivo dell'azienda, Operatore compreso, MUST poter scaricare il logo della propria azienda.
Chi non è Dipendente attivo di quell'azienda MUST NOT riceverlo.

#### Scenario: Operatore che legge il logo
- **GIVEN** l'azienda ha un logo PNG
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/logo`
- **THEN** il sistema risponde 200 con l'immagine, `Content-Type: image/png` e un ETag pari alla versione del logo

#### Scenario: Logo non cambiato
- **WHEN** l'app richiede il logo con `If-None-Match` uguale alla versione corrente
- **THEN** il sistema risponde 304 senza corpo

#### Scenario: Azienda senza logo
- **WHEN** un Dipendente chiama `GET /api/v1/aziende/{aziendaId}/logo` per un'azienda senza logo
- **THEN** il sistema risponde 404

#### Scenario: Logo di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda B chiama `GET /api/v1/aziende/{B}/logo`
- **THEN** il sistema risponde 404 anche se l'azienda B ha un logo

### Requirement: Versione del logo nel profilo
La risposta di `GET /api/v1/me` SHALL indicare per ogni azienda dell'utente la versione del logo (`logoVersione`),
null se l'azienda non ha un logo, senza includere l'immagine.

#### Scenario: Profilo con e senza logo
- **GIVEN** l'utente è Dipendente dell'azienda A, con logo, e dell'azienda B, senza logo
- **WHEN** chiama `GET /api/v1/me`
- **THEN** l'azienda A ha `logoVersione` valorizzata e l'azienda B ha `logoVersione` null

### Requirement: Dati per la fattura elettronica
L'Amministratore MUST poter impostare regime fiscale, dati REA, capitale sociale, prefisso del numero, giorni di
pagamento predefiniti e ultimo numero usato nell'anno.

#### Scenario: Ultimo numero usato
- **WHEN** l'Amministratore indica 14 come ultimo numero del 2027 prima di emettere fatture
- **THEN** la prima emissione del 2027 riceve il numero 15

#### Scenario: Prefisso troppo lungo
- **WHEN** il prefisso ha più di 6 caratteri
- **THEN** il sistema risponde 400

#### Scenario: Ufficio
- **WHEN** un utente Ufficio modifica questi dati
- **THEN** il sistema risponde 403

### Requirement: Posta in uscita dell'azienda
L'Amministratore MUST poter configurare la posta in uscita: provider (Gmail o Microsoft 365), server, porta, utente, password, mittente e CCN facoltativo. La connessione al server MUST essere cifrata.

#### Scenario: Configurazione Gmail
- **WHEN** l'Amministratore sceglie Gmail
- **THEN** server e porta sono precompilati e può salvare utente, password, mittente e CCN

#### Scenario: Ufficio
- **WHEN** un Ufficio o un Operatore chiede o modifica la configurazione della posta
- **THEN** il sistema risponde 403

#### Scenario: Isolamento tra aziende
- **WHEN** l'Amministratore di un'azienda chiede la configurazione di un'altra
- **THEN** il sistema risponde 404

### Requirement: Riservatezza della password di posta
Il sistema MUST conservare la password cifrata e MUST NOT restituirla né scriverla nei log.

#### Scenario: Rilettura
- **WHEN** si rileggono le impostazioni salvate
- **THEN** la risposta dice solo che una password è impostata

#### Scenario: Password invariata
- **WHEN** si cambia il CCN lasciando vuota la password
- **THEN** resta quella salvata

#### Scenario: Cambio di server o utente
- **WHEN** si cambiano server, porta o utente senza reinserire la password
- **THEN** il sistema risponde 400

### Requirement: Email di prova
L'Amministratore MUST poter spedire un'email di prova al proprio indirizzo con la configurazione salvata.

#### Scenario: Prova riuscita
- **WHEN** l'Amministratore sceglie "Invia email di prova" con credenziali valide
- **THEN** riceve l'email

#### Scenario: Prova fallita
- **WHEN** le credenziali sono sbagliate
- **THEN** l'app mostra il motivo senza mostrare la password
