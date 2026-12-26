# Spec Delta

## ADDED Requirements

### Requirement: Invio del preventivo per email
Per un preventivo non in bozza, Amministratore e Ufficio MUST poterlo spedire dall'app con in allegato lo stesso PDF conservato, dopo aver visto e potuto modificare destinatario, oggetto e testo. Il sistema MUST NOT spedire senza una conferma esplicita e MUST aggiungere in CCN l'indirizzo configurato.

#### Scenario: Preventivo inviato
- **WHEN** l'Ufficio sceglie "Scrivi email" sul preventivo 12/2027 di un cliente con email e conferma
- **THEN** il cliente riceve l'email con il PDF identico a quello conservato, e il CCN configurato ne riceve copia

#### Scenario: Testo modificato
- **WHEN** l'Ufficio cambia destinatario, oggetto e testo prima di confermare
- **THEN** l'email parte con i valori modificati

#### Scenario: Cliente senza email
- **WHEN** si apre la finestra di invio per un cliente senza email valida
- **THEN** il destinatario è vuoto e senza un indirizzo valido l'invio è rifiutato con 400

#### Scenario: Preventivo in bozza
- **WHEN** si chiede di spedire un preventivo in bozza
- **THEN** il sistema risponde 409 e l'app non mostra "Scrivi email"

#### Scenario: Posta non configurata
- **WHEN** l'azienda non ha configurato la posta
- **THEN** l'app dice che va configurata nelle Impostazioni e l'invio risponde 409

#### Scenario: Server di posta in errore
- **WHEN** il server di posta rifiuta le credenziali o non risponde
- **THEN** l'app mostra un messaggio comprensibile e nessun invio viene registrato

#### Scenario: Preventivo di un'altra azienda
- **WHEN** si chiede di spedire un preventivo di un'altra azienda
- **THEN** il sistema risponde 404 e non spedisce nulla

#### Scenario: Operatore
- **WHEN** un Operatore chiede di spedire un preventivo
- **THEN** il sistema risponde 403 e non restituisce né il PDF né gli importi

### Requirement: Storico degli invii
Il sistema MUST registrare ogni invio riuscito sul preventivo, con data e ora, destinatario, oggetto e autore. Le registrazioni MUST NOT essere modificabili.

#### Scenario: Secondo invio
- **WHEN** lo stesso preventivo viene spedito due volte
- **THEN** la scheda mostra due invii, dal più recente

#### Scenario: Storico di un'altra azienda
- **WHEN** si chiede la scheda di un preventivo di un'altra azienda
- **THEN** il sistema risponde 404 e non mostra gli invii

#### Scenario: Operatore
- **WHEN** un Operatore chiede la scheda di un preventivo
- **THEN** il sistema risponde 403
