## ADDED Requirements

### Requirement: Listino del preventivo
Ogni preventivo SHALL avere un listino, oppure il prezzo base. L'app MUST proporre quello del cliente scelto e SHALL permettere di cambiarlo finché è in bozza. Il listino MUST NOT comparire nel PDF.

#### Scenario: Proposta dal cliente
- **WHEN** l'Ufficio crea un preventivo per un cliente con listino "Rivenditori"
- **THEN** il preventivo ha "Rivenditori"

#### Scenario: Scelta diversa
- **WHEN** l'Ufficio sceglie un altro listino o il prezzo base
- **THEN** il preventivo conserva la scelta, senza cambiare il listino del cliente

#### Scenario: Variante, revisione e copia
- **WHEN** si crea una variante di commessa, una revisione o una copia
- **THEN** il nuovo preventivo ha il listino dell'origine, con le stesse righe e gli stessi prezzi

#### Scenario: Preventivo non in bozza
- **WHEN** si cambia il listino di un preventivo inviato o accettato
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si salva un preventivo con il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva un preventivo
- **THEN** il sistema risponde 403 e non riceve importi

### Requirement: Ricalcolo al cambio di listino
Quando in una bozza cambia il listino, anche perché cambia il cliente, l'app MUST chiedere se ricalcolare. Il ricalcolo SHALL riprezzare le sole righe da articolo, mantenendo quantità e sconti.

#### Scenario: Ricalcolo confermato
- **GIVEN** una riga "BAT-LI-100" a 890,00 € ritoccata a 870,00 € con sconto 5%
- **WHEN** si passa a "Rivenditori" e si conferma
- **THEN** il prezzo è 820,00 €, lo sconto resta 5% e i totali sono ricalcolati

#### Scenario: Ricalcolo rifiutato
- **WHEN** si cambia listino senza ricalcolare
- **THEN** le righe esistenti mantengono i prezzi e quelle aggiunte dopo usano il nuovo listino

#### Scenario: Altre righe
- **WHEN** si ricalcola un preventivo con righe di manodopera e libere
- **THEN** quelle righe non cambiano
