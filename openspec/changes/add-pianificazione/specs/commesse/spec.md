## ADDED Requirements

### Requirement: Vincoli di pianificazione delle fasi
Amministratore e Ufficio MUST poter indicare su una fase inizio minimo, scadenza, persona preferita e la fase dopo cui viene.

#### Scenario: Precedenza circolare
- **WHEN** si imposta A dopo B e B dopo A
- **THEN** il sistema risponde 400

#### Scenario: Fase di un'altra commessa
- **WHEN** si indica come precedente una fase di un'altra commessa
- **THEN** il sistema risponde 400

#### Scenario: Date invertite
- **WHEN** la scadenza precede l'inizio minimo
- **THEN** il sistema risponde 400
