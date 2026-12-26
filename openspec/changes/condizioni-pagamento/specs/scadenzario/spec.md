# Spec Delta

## ADDED Requirements

### Requirement: Modalità prevista della scadenza
Lo scadenzario SHALL mostrare e permettere di filtrare la modalità prevista: quella della fattura emessa o quella di acquisto del fornitore. Registrando un pagamento, l'app SHALL proporre il metodo corrispondente, modificabile.

#### Scenario: Incasso con Ri.Ba.
- **WHEN** si filtra per "Ri.Ba."
- **THEN** compaiono le sole scadenze di documenti con quella modalità

#### Scenario: Metodo proposto
- **WHEN** si registra l'incasso di una fattura con modalità "Contanti"
- **THEN** il metodo proposto è Contanti

#### Scenario: Scadenza libera
- **WHEN** la scadenza non nasce da una fattura
- **THEN** non ha una modalità prevista e il metodo proposto è Bonifico

#### Scenario: Operatore
- **WHEN** un Operatore chiede lo scadenzario
- **THEN** il sistema risponde 403 e non riceve importi
