# peso-allestimento Specification

## Purpose

Stima del peso dell'allestimento e confronto con la portata del veicolo.

## Requirements

### Requirement: Peso e portata residua
Il sistema SHALL stimare il peso dell'allestimento dai materiali e confrontarlo con massa massima, massa in ordine di marcia e riserva per persone e bagagli.

#### Scenario: Portata sufficiente
- **GIVEN** un veicolo da 3.500 kg, 2.100 kg in ordine di marcia, 4 posti, lungo 6 m
- **WHEN** l'allestimento pesa 620 kg
- **THEN** la riserva proposta è 325 kg e la portata residua 455 kg

#### Scenario: Portata superata
- **WHEN** la portata residua è negativa
- **THEN** commessa e preventivo mostrano un avviso con i chili in eccesso

#### Scenario: Componenti senza peso
- **WHEN** alcuni materiali non hanno il peso
- **THEN** la stima è indicata come parziale e li elenca

#### Scenario: Masse mancanti
- **WHEN** il veicolo non ha le masse
- **THEN** il sistema mostra solo il peso dell'allestimento e chiede di completare la scheda

#### Scenario: Altra azienda
- **WHEN** si chiede il peso di una commessa di un'altra azienda
- **THEN** il sistema risponde 404
