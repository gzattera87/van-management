# autenticazione Specification

## Purpose
Accesso all'app con Firebase Authentication (Google o email e password), creazione dell'account utente, collegamento ai dipendenti, primo avvio della piattaforma, protezione delle API e sessione persistente.

## Requirements

### Requirement: Accesso con Google o email e password
Il sistema MUST consentire l'accesso tramite Firebase Authentication con account
Google oppure con email e password, e SHALL accettare solo account con email verificata.

#### Scenario: Accesso con Google
- **WHEN** una persona completa il login Google con un'email che corrisponde a un Dipendente attivo
- **THEN** l'app mostra la pagina iniziale del suo ruolo nell'azienda corrente

#### Scenario: Registrazione con email e password
- **WHEN** una persona si registra con email e password dalla pagina di login
- **THEN** Firebase invia l'email di verifica
- **AND** l'app mostra "Controlla la posta e conferma l'indirizzo, poi accedi"
- **AND** finché l'email non è verificata le API rispondono 403

#### Scenario: Password dimenticata
- **WHEN** l'utente sceglie "Password dimenticata" e inserisce la sua email
- **THEN** Firebase invia il link di reimpostazione e l'app conferma l'invio

#### Scenario: Login annullato
- **WHEN** l'utente chiude la finestra di login Google senza completarla
- **THEN** l'app resta sulla schermata di login e non chiama le API protette

### Requirement: Account utente e collegamento ai dipendenti
Al primo accesso il sistema MUST creare un `Utente` con Firebase UID ed email, e
SHALL collegarlo (UtenteId) a ogni Dipendente, in qualunque azienda, con la stessa
email (confronto case-insensitive) e senza utente collegato. Il collegamento SHALL
essere ripetuto a ogni accesso, così un dipendente censito in seguito viene
collegato al login successivo. Un Utente SHALL essere collegato a un Dipendente
anche accettandone l'invito (vedi `inviti-dipendenti`), con qualunque email.

#### Scenario: Primo accesso di un dipendente censito
- **WHEN** `mario.rossi@gmail.com`, verificato, accede per la prima volta
- **AND** esiste un Dipendente attivo con quell'email nell'azienda "Verde Brianza"
- **THEN** il sistema crea l'Utente e collega il Dipendente
- **AND** `/me` elenca "Verde Brianza" tra le aziende dell'utente

#### Scenario: Persona censita in due aziende
- **WHEN** un utente ha la stessa email come Dipendente in due aziende
- **THEN** dopo il login è collegato a entrambe e l'app mostra il selettore dell'azienda

#### Scenario: Account non censito
- **WHEN** un utente autenticato non è collegato ad alcun Dipendente attivo e non è Gestore della piattaforma
- **THEN** `/me` restituisce un elenco di aziende vuoto
- **AND** l'app mostra "Il tuo account non è abilitato: chiedi all'amministratore" con il pulsante "Esci"
- **AND** la pagina spiega "Se hai ricevuto un link o un QR code di invito, aprilo o inquadralo con la fotocamera"

#### Scenario: Dipendente già collegato a un altro utente
- **WHEN** un Dipendente è già collegato a un Utente e un altro Utente con la stessa email accede
- **THEN** il sistema non cambia il collegamento esistente

#### Scenario: Collegamento tramite invito con un'email diversa
- **WHEN** un utente con email `luca.b.92@gmail.com` accetta l'invito del Dipendente censito come `luca.bianchi@gmail.com`
- **THEN** il Dipendente è collegato a quell'utente e `/me` elenca la sua azienda
- **AND** ai login successivi il collegamento resta invariato

### Requirement: Primo avvio della piattaforma
Il sistema SHALL, al primo accesso dell'email configurata in `Bootstrap:AdminEmail`
quando non esiste alcuna azienda, creare in un'unica transazione l'Azienda "La mia
azienda", il Dipendente Amministratore con RegistraOre = true collegato all'utente,
e impostare l'utente come Gestore della piattaforma.

#### Scenario: Database vuoto
- **WHEN** la persona con l'email di bootstrap accede e non esiste alcuna azienda
- **THEN** l'app mostra l'azienda "La mia azienda" con l'utente Amministratore
- **AND** l'Amministratore può rinominarla nelle Impostazioni

#### Scenario: Aziende già presenti
- **WHEN** esiste almeno un'azienda e accede l'email di bootstrap non censita
- **THEN** il sistema non crea alcuna azienda

### Requirement: Protezione delle API
Le API sotto `/api/v1` SHALL richiedere un token JWT Firebase valido emesso per il
progetto Firebase configurato.

#### Scenario: Richiesta senza token
- **WHEN** un client chiama un endpoint `/api/v1/*` senza header Authorization
- **THEN** il sistema risponde 401 con un ProblemDetails

#### Scenario: Token scaduto o di un altro progetto
- **WHEN** un client invia un token scaduto o con audience diversa dal progetto
- **THEN** il sistema risponde 401

#### Scenario: Health check pubblico
- **WHEN** un client chiama `GET /health`
- **THEN** il sistema risponde 200 senza richiedere autenticazione

### Requirement: Profilo dell'utente corrente
Il sistema MUST esporre i dati dell'utente autenticato tramite `GET /api/v1/me`,
con le aziende in cui è Dipendente attivo.

#### Scenario: Lettura profilo
- **WHEN** un utente autenticato chiama `GET /api/v1/me`
- **THEN** il sistema restituisce `id`, `email`, `nomeVisualizzato`, `gestorePiattaforma`
  e `aziende[]` con `id`, `ragioneSociale`, `dipendenteId`, `ruolo`, `registraOre`
- **AND** non restituisce il Firebase UID né tariffe

### Requirement: Sessione persistente sull'app
L'app SHALL mantenere la sessione e l'ultima azienda scelta tra un'apertura e
l'altra finché l'utente non esce esplicitamente. Se sul dispositivo è attivo lo
sblocco biometrico, la sessione resta aperta ma l'app SHALL mostrarsi solo dopo
la conferma biometrica (vedi `sblocco-biometrico`).

#### Scenario: Riapertura dell'app
- **WHEN** l'utente riapre la PWA dopo averla chiusa, senza sblocco biometrico attivo
- **THEN** l'app mostra direttamente la scheda iniziale dell'ultima azienda usata senza richiedere il login

#### Scenario: Riapertura con sblocco biometrico attivo
- **WHEN** l'utente riapre la PWA dopo averla chiusa, con lo sblocco biometrico attivo
- **THEN** l'app mostra la schermata "App bloccata" senza richiedere il login
- **AND** dopo la conferma biometrica mostra la scheda iniziale dell'ultima azienda usata

#### Scenario: Logout
- **WHEN** l'utente sceglie "Esci"
- **THEN** l'app cancella la sessione locale, compresa l'impostazione di sblocco biometrico del dispositivo, e torna alla schermata di login
