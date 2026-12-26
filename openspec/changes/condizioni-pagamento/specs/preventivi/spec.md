# Spec Delta

## ADDED Requirements

### Requirement: Pagamento nel preventivo
Ogni nuovo preventivo SHALL avere condizione e modalità di pagamento, proposte dal cliente o dalle predefinite e modificabili finché è in bozza. Il PDF SHALL riportarle insieme all'eventuale testo libero.

#### Scenario: Proposta dal cliente
- **WHEN** l'Ufficio crea un preventivo per un cliente con "30/60 fine mese" e "Ri.Ba."
- **THEN** il preventivo le riporta, modificabili

#### Scenario: PDF
- **WHEN** si genera il PDF di un preventivo a "30 giorni", con bonifico e il testo "30% alla conferma"
- **THEN** la sezione del pagamento riporta tutte e tre le informazioni

#### Scenario: Variante, revisione e copia
- **WHEN** si crea una variante, una revisione o una copia
- **THEN** il nuovo preventivo ha condizione e modalità dell'origine

#### Scenario: Preventivo già presente
- **WHEN** si apre un preventivo creato prima di questa funzione
- **THEN** mostra il solo testo libero e il suo PDF conservato non cambia

#### Scenario: Preventivo non in bozza
- **WHEN** si cambia la condizione di un preventivo inviato o accettato
- **THEN** il sistema risponde 409

#### Scenario: Condizione di un'altra azienda
- **WHEN** si salva un preventivo con condizione o modalità di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva un preventivo
- **THEN** il sistema risponde 403 e non riceve importi
