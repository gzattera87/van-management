## ADDED Requirements

### Requirement: Preventivo di variante
Amministratore e Ufficio MUST poter creare un preventivo legato a una commessa aperta. Cliente e
veicolo SHALL essere quelli della commessa e le righe MAY avere quantità negativa.

#### Scenario: Nuova variante
- **WHEN** l'Ufficio crea una variante della commessa 7/2027
- **THEN** si apre l'editor del preventivo con cliente e veicolo già impostati e non modificabili

#### Scenario: Quantità negativa
- **WHEN** nella variante si inserisce una riga con quantità -1
- **THEN** il suo importo è negativo e riduce il totale

#### Scenario: Quantità negativa in un preventivo normale
- **WHEN** si salva una quantità negativa in un preventivo che non è una variante
- **THEN** il sistema risponde 400

#### Scenario: Titolo del PDF
- **WHEN** si genera il PDF di una variante
- **THEN** il documento indica la commessa a cui si riferisce

#### Scenario: Commessa di un'altra azienda
- **WHEN** si crea una variante di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore crea una variante
- **THEN** il sistema risponde 403
