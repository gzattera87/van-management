## ADDED Requirements

### Requirement: Dati del veicolo per il collaudo
Amministratore e Ufficio MUST poter registrare lunghezza e data di prima immatricolazione del veicolo, entrambe facoltative.

#### Scenario: Lunghezza non plausibile
- **WHEN** si salva una lunghezza di 600 mm o di 20.000 mm
- **THEN** il sistema risponde 400

#### Scenario: Data futura
- **WHEN** la prima immatricolazione è nel futuro
- **THEN** il sistema risponde 400
