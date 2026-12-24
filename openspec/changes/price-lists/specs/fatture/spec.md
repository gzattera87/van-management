## ADDED Requirements

### Requirement: Righe da articolo in fattura
Nelle fatture con righe modificabili l'app MUST permettere di aggiungere una riga scegliendo un articolo, che riceve descrizione, unità, aliquota e prezzo secondo il listino della fattura.

#### Scenario: Vendita al banco da listino
- **WHEN** in una fattura libera con "Rivenditori" si sceglie "BAT-LI-100"
- **THEN** la riga ha 820,00 €, modificabile

#### Scenario: Articolo di un'altra azienda
- **WHEN** si salva una riga con un articolo di un'altra azienda
- **THEN** il sistema risponde 400

### Requirement: Listino della fattura
Nelle fatture libere e a consuntivo in bozza Amministratore e Ufficio MUST poter scegliere il listino, proposto rispettivamente dal cliente e dalla commessa. Al cambio l'app MUST chiedere se ricalcolare le righe da articolo, mantenendo quantità e sconti.

#### Scenario: Proposta dal cliente
- **WHEN** si crea una fattura libera per un cliente con "Rivenditori"
- **THEN** la fattura ha "Rivenditori"

#### Scenario: Ricalcolo confermato
- **WHEN** si cambia listino e si conferma il ricalcolo
- **THEN** le righe da articolo hanno i prezzi del nuovo listino e le righe scritte a mano non cambiano

#### Scenario: Fattura emessa
- **WHEN** si cambia il listino di una fattura emessa
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si salva una fattura con il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva una fattura
- **THEN** il sistema risponde 403 e non riceve importi

### Requirement: Listino nelle fatture derivate
Acconto, saldo e nota di credito SHALL riportare il listino della commessa o della fattura d'origine e i prezzi già concordati; il listino MUST NOT essere modificabile.

#### Scenario: Saldo
- **GIVEN** una commessa con "Rivenditori" il cui listino ha cambiato prezzi dopo l'accettazione
- **WHEN** si crea il saldo
- **THEN** le righe hanno i prezzi del preventivo accettato

#### Scenario: Tentativo di cambio
- **WHEN** si salva un listino diverso su un acconto, un saldo o una nota di credito
- **THEN** il sistema risponde 400
