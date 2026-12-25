## MODIFIED Requirements

### Requirement: Fattura a consuntivo
Per un Intervento senza preventivo il sistema SHALL proporre una bozza di fattura con materiali prelevati al prezzo del listino della commessa (o al prezzo base), ore alla tariffa della lavorazione e costi esterni con il ricarico indicato.

#### Scenario: Piccola manutenzione
- **GIVEN** un Intervento con una pompa a prezzo base 95,00 € e 90 minuti a 42,00 €/h
- **WHEN** l'Ufficio chiede la fattura a consuntivo
- **THEN** la bozza ha righe da 95,00 € e 63,00 €, modificabili prima dell'emissione

#### Scenario: Con listino
- **GIVEN** lo stesso Intervento con un listino che prezza la pompa 88,00 €
- **WHEN** l'Ufficio chiede la fattura a consuntivo
- **THEN** la riga della pompa è di 88,00 € e la bozza riporta il listino

#### Scenario: Ricavo ancora da fatturare
- **WHEN** si apre il consuntivo di quell'Intervento prima di fatturarlo
- **THEN** il ricavo stimato usa gli stessi prezzi della proposta

#### Scenario: Commessa con preventivo
- **WHEN** si chiede la fattura a consuntivo di una commessa con preventivo
- **THEN** il sistema risponde 409 e propone il saldo

#### Scenario: Commessa di un'altra azienda
- **WHEN** si chiede la fattura a consuntivo di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiede la fattura a consuntivo
- **THEN** il sistema risponde 403 e non riceve importi
