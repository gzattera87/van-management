## MODIFIED Requirements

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
