## ADDED Requirements

### Requirement: Listino predefinito del cliente
Amministratore e Ufficio MUST poter indicare su un cliente o potenziale un listino predefinito, facoltativo, proposto nei suoi nuovi documenti.

#### Scenario: Associazione
- **WHEN** l'Ufficio assegna il listino "Rivenditori" a "Camper Sud srl"
- **THEN** i nuovi documenti di quel cliente propongono "Rivenditori"

#### Scenario: Predefinito disattivato
- **WHEN** il listino predefinito del cliente è disattivato
- **THEN** i nuovi documenti propongono il prezzo base

#### Scenario: Cambio del predefinito
- **WHEN** si cambia il listino predefinito di un cliente
- **THEN** i suoi documenti esistenti non cambiano

#### Scenario: Listino di un'altra azienda
- **WHEN** si salva un soggetto con il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva un soggetto
- **THEN** il sistema risponde 403
