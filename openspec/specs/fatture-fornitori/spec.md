# fatture-fornitori Specification

## Purpose

Fatture ricevute dai fornitori, importate dai file del portale o inserite a mano.

## Requirements

### Requirement: Importazione dall'XML
Amministratore e Ufficio MUST poter importare fatture ricevute in XML o p7m, singole o in zip, con un'anteprima prima della conferma.

#### Scenario: Fornitore conosciuto
- **WHEN** si importa una fattura di un fornitore presente in anagrafica
- **THEN** l'anteprima mostra fornitore, importi e scadenze e la conferma li registra

#### Scenario: Fornitore nuovo
- **WHEN** la partita IVA del fornitore non è in anagrafica
- **THEN** l'anteprima propone di crearlo con i dati del file

#### Scenario: Fattura già registrata
- **WHEN** si importa due volte lo stesso file
- **THEN** la seconda volta risulta già presente e non si duplica

#### Scenario: Destinatario diverso
- **WHEN** la fattura è intestata a un'altra partita IVA
- **THEN** il file è rifiutato con il motivo

#### Scenario: File pericoloso o non valido
- **WHEN** il file contiene entità esterne, supera 5 MB o non è una fattura
- **THEN** è rifiutato senza effetti sugli altri file

### Requirement: Inserimento a mano
Amministratore e Ufficio MUST poter registrare una fattura del fornitore senza file.

#### Scenario: Somma delle scadenze
- **WHEN** le scadenze non corrispondono al totale
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore chiede le fatture dei fornitori
- **THEN** il sistema risponde 403
