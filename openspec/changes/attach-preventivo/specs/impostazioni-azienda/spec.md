# Spec Delta

## ADDED Requirements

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
