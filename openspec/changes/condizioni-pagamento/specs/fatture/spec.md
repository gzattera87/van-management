# Spec Delta

## MODIFIED Requirements

### Requirement: Scadenze d'incasso
L'emissione SHALL creare le scadenze d'incasso, la cui somma MUST essere uguale al totale. Se non sono indicate a mano, SHALL essere calcolate dalla condizione di pagamento della fattura.

#### Scenario: Una scadenza predefinita
- **WHEN** si emette una fattura con condizione "30 giorni"
- **THEN** nasce una scadenza per l'intero importo, 30 giorni dopo la data

#### Scenario: Più rate
- **WHEN** si emette una fattura da 957,60 € del 15 marzo 2027 con condizione "30/60 fine mese"
- **THEN** nascono due scadenze da 478,80 €, il 30 aprile e il 31 maggio 2027

#### Scenario: Scadenze corrette a mano
- **WHEN** prima di emettere si cambiano le date o gli importi proposti, mantenendo il totale
- **THEN** la fattura nasce con quelle scadenze

#### Scenario: Scadenze che non quadrano
- **WHEN** le scadenze indicate non sommano al totale
- **THEN** il sistema risponde 400

## ADDED Requirements

### Requirement: Pagamento nella fattura
Ogni fattura SHALL avere condizione e modalità di pagamento, modificabili in bozza. Per le fatture di una commessa SHALL essere proposte dal preventivo accettato; in mancanza, e nelle fatture libere, dal cliente e poi dalle predefinite.

#### Scenario: Acconto e saldo da preventivo
- **GIVEN** un preventivo accettato con "30/60 fine mese" e "Ri.Ba."
- **WHEN** si creano acconto e saldo della commessa
- **THEN** entrambe le bozze le riportano, anche se nel frattempo l'accordo del cliente è cambiato

#### Scenario: Fattura libera
- **WHEN** si crea una fattura libera per un cliente senza condizione propria
- **THEN** la bozza ha la condizione e la modalità predefinite dell'azienda

#### Scenario: Scadenze proposte
- **WHEN** in una bozza si cambiano condizione, data o righe e si salva
- **THEN** l'app mostra le scadenze ricalcolate, prima dell'emissione

#### Scenario: Nota di credito
- **WHEN** si crea una nota di credito
- **THEN** riporta la modalità della fattura e non ha rate

#### Scenario: Fattura emessa
- **WHEN** si cambiano condizione o modalità di una fattura emessa
- **THEN** il sistema risponde 409

#### Scenario: Riferimento di un'altra azienda
- **WHEN** si salva una fattura con condizione o modalità di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva una fattura
- **THEN** il sistema risponde 403 e non riceve importi
