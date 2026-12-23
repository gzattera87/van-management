# prelievi-officina Specification

## Purpose

Prelievo e reso dei materiali delle commesse da parte di chi lavora in officina.

## Requirements

### Requirement: Materiali della commessa
Ogni dipendente attivo SHALL vedere i materiali previsti da una commessa attiva con quantità prevista, prelevata e giacenza, senza costi.

#### Scenario: Elenco dei materiali
- **WHEN** Luca apre i materiali della commessa 7/2027
- **THEN** vede 11 m di cavo previsti e 0 prelevati, senza alcun costo

#### Scenario: Altra azienda
- **WHEN** si chiedono i materiali di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Prelievo e reso
Ogni dipendente attivo MUST poter prelevare i materiali previsti, materiali extra cercati per codice o descrizione, e restituire
quelli non usati.

#### Scenario: Prelievo del previsto
- **WHEN** Luca conferma il prelievo di 11 m di cavo
- **THEN** la giacenza cala di 11 m e il materiale risulta prelevato

#### Scenario: Materiale non previsto
- **WHEN** Luca preleva una staffa non presente nel budget
- **THEN** il prelievo è salvato e la commessa lo mostra come extra

#### Scenario: Giacenza insufficiente
- **WHEN** Luca preleva più della giacenza
- **THEN** il prelievo è salvato con l'avviso "Giacenza negativa: avvisa l'ufficio"

#### Scenario: Reso oltre il prelevato
- **WHEN** si restituisce più di quanto prelevato sulla commessa
- **THEN** il sistema risponde 400

#### Scenario: Commessa chiusa
- **WHEN** si preleva su una commessa consegnata o annullata
- **THEN** il sistema risponde 409

#### Scenario: Prelievo senza rete
- **WHEN** Luca preleva senza rete e l'invio viene ripetuto
- **THEN** al ritorno della connessione nasce un solo movimento
