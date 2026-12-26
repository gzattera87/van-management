# Spec Delta

## Purpose

Condizioni di pagamento dell'azienda, composte da una o più rate, da cui si calcolano le scadenze delle fatture emesse e ricevute.

## ADDED Requirements

### Requirement: Anagrafica delle condizioni di pagamento
L'Amministratore MUST poter gestire condizioni con nome unico per azienda, descrizione per i documenti e da 1 a 12 rate. L'Ufficio SHALL poterle leggere e usare.

#### Scenario: Nuova condizione
- **WHEN** l'Amministratore crea "30/60 fine mese" con due rate del 50% a 30 e 60 giorni fine mese
- **THEN** la condizione è disponibile su soggetti, preventivi e fatture

#### Scenario: Percentuali che non quadrano
- **WHEN** si salva una condizione le cui rate sommano al 90%
- **THEN** il sistema risponde 400 sul campo `rate`

#### Scenario: Nome duplicato
- **WHEN** si crea una condizione con il nome di un'altra, anche disattivata
- **THEN** il sistema risponde 409

#### Scenario: Ufficio che modifica
- **WHEN** un utente Ufficio crea o modifica una condizione
- **THEN** il sistema risponde 403

#### Scenario: Operatore
- **WHEN** un Operatore chiede l'elenco delle condizioni
- **THEN** il sistema risponde 403

#### Scenario: Condizione di un'altra azienda
- **WHEN** si apre o si modifica la condizione di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Condizione predefinita
Ogni azienda SHALL avere una sola condizione predefinita, attiva, usata quando né il documento né il cliente ne indicano una.

#### Scenario: Cambio della predefinita
- **WHEN** l'Amministratore imposta "Rimessa diretta" come predefinita
- **THEN** la precedente smette di esserlo

#### Scenario: Predefinita da disattivare
- **WHEN** si disattiva o si elimina la condizione predefinita
- **THEN** il sistema risponde 400 e chiede di sceglierne prima un'altra

#### Scenario: Azienda già esistente
- **GIVEN** un'azienda con 60 giorni di pagamento predefiniti
- **WHEN** si aggiorna l'app
- **THEN** la sua condizione predefinita è "60 giorni"

#### Scenario: Azienda nuova
- **WHEN** si crea un'azienda
- **THEN** ha già le condizioni più comuni e "30 giorni" è la predefinita

### Requirement: Calcolo delle scadenze
Il sistema SHALL calcolare dalla data del documento una scadenza per rata, con importi arrotondati al centesimo la cui somma MUST essere uguale al totale. La differenza di arrotondamento SHALL andare sull'ultima rata.

#### Scenario: Tre rate uguali
- **WHEN** un totale di 100,00 € si divide in rate del 33,33%, 33,33% e 33,34%
- **THEN** le scadenze sono 33,33 €, 33,33 € e 33,34 €

#### Scenario: Giorni dalla data
- **WHEN** la rata è a 30 giorni e il documento è del 10 marzo 2027
- **THEN** la scadenza è il 9 aprile 2027

#### Scenario: Fine mese
- **GIVEN** un documento del 31 gennaio 2027
- **WHEN** le rate sono a 30 e 60 giorni fine mese
- **THEN** le scadenze sono il 28 febbraio e il 31 marzo 2027

#### Scenario: Giorno del mese successivo
- **WHEN** la rata è a 30 giorni fine mese più 10 giorni e il documento è del 15 marzo 2027
- **THEN** la scadenza è il 10 maggio 2027

### Requirement: Condizione in uso
Le rate di una condizione usata da un preventivo o da una fattura MUST NOT cambiare. Eliminare una condizione usata, anche solo da un soggetto, SHALL disattivarla.

#### Scenario: Rate di una condizione usata
- **WHEN** si cambiano le rate di una condizione già usata in una fattura
- **THEN** il sistema risponde 409 e propone di crearne una nuova

#### Scenario: Nome di una condizione usata
- **WHEN** si cambia solo il nome o la descrizione
- **THEN** la modifica è salvata e i documenti esistenti mantengono la descrizione precedente

#### Scenario: Eliminazione
- **WHEN** si elimina una condizione usata da un cliente
- **THEN** è disattivata e non si può più scegliere per altri soggetti o documenti
