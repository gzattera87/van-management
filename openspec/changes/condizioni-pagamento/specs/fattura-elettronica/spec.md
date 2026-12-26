# Spec Delta

## ADDED Requirements

### Requirement: Dati di pagamento nell'XML
L'XML SHALL riportare il codice della modalità scelta e una voce per ogni scadenza, con data e importo. PDF e XML MUST indicare le stesse scadenze.

#### Scenario: Pagamento a rate
- **WHEN** si emette una fattura con due scadenze e modalità Ri.Ba.
- **THEN** l'XML indica il pagamento a rate (TP01) e due voci MP12, ed è valido sullo schema

#### Scenario: Pagamento unico
- **WHEN** si emette una fattura con una sola scadenza
- **THEN** l'XML indica il pagamento completo (TP02)

#### Scenario: PDF leggibile
- **WHEN** si scarica il PDF di una fattura con modalità "Bonifico"
- **THEN** riporta "Bonifico" e le scadenze, non il codice MP05
