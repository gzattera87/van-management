## ADDED Requirements

### Requirement: Listino della commessa
Una commessa aperta da un preventivo SHALL ereditarne il listino, non modificabile. Un Intervento senza preventivo SHALL ricevere quello del cliente, modificabile da Amministratore e Ufficio finché non è fatturato.

#### Scenario: Da preventivo accettato
- **WHEN** si apre la commessa da un preventivo con "Rivenditori", anche se il cliente nel frattempo ha un altro predefinito
- **THEN** la commessa ha "Rivenditori"

#### Scenario: Intervento senza preventivo
- **WHEN** l'Ufficio apre un Intervento per un cliente con "Rivenditori"
- **THEN** il listino proposto è "Rivenditori" e si può cambiare

#### Scenario: Commessa con preventivo
- **WHEN** si cambia il listino di una commessa nata da un preventivo
- **THEN** il sistema risponde 409

#### Scenario: Intervento già fatturato
- **WHEN** si cambia il listino di un Intervento con una fattura, anche in bozza
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si indica il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Officina
- **WHEN** un Operatore apre la commessa in Officina
- **THEN** la risposta non contiene listino né prezzi
