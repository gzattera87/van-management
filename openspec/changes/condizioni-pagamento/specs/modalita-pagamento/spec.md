# Spec Delta

## Purpose

Modalità con cui si incassa e si paga (bonifico, contanti, Ri.Ba. e altre), ciascuna con il codice previsto dalla fattura elettronica.

## ADDED Requirements

### Requirement: Anagrafica delle modalità di pagamento
L'Amministratore MUST poter gestire modalità con nome unico per azienda e un codice ammesso dalla fattura elettronica. L'Ufficio SHALL poterle leggere e usare. Più modalità MAY avere lo stesso codice.

#### Scenario: Due modalità con lo stesso codice
- **WHEN** l'Amministratore crea "POS" e "PayPal", entrambe con codice MP08
- **THEN** sono due scelte distinte e nell'XML risultano entrambe MP08

#### Scenario: Codice non ammesso
- **WHEN** si salva una modalità con codice "MP99"
- **THEN** il sistema risponde 400 sul campo `codice`

#### Scenario: Nome duplicato
- **WHEN** si crea una modalità con il nome di un'altra, anche disattivata
- **THEN** il sistema risponde 409

#### Scenario: Ufficio che modifica
- **WHEN** un utente Ufficio crea o modifica una modalità
- **THEN** il sistema risponde 403

#### Scenario: Operatore
- **WHEN** un Operatore chiede l'elenco delle modalità
- **THEN** il sistema risponde 403

#### Scenario: Modalità di un'altra azienda
- **WHEN** si apre o si modifica la modalità di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Modalità iniziali e predefinita
Ogni azienda SHALL avere le modalità più comuni e una sola predefinita attiva, inizialmente Bonifico.

#### Scenario: Azienda già esistente
- **WHEN** si aggiorna l'app
- **THEN** l'azienda ha Bonifico, Contanti, Carta di pagamento, Ri.Ba. e Assegno, e le fatture esistenti mantengono la propria modalità

#### Scenario: Predefinita da disattivare
- **WHEN** si disattiva o si elimina la modalità predefinita
- **THEN** il sistema risponde 400 e chiede di sceglierne prima un'altra

### Requirement: Modalità in uso
Il codice di una modalità usata in una fattura MUST NOT cambiare. Eliminare una modalità usata, anche solo da un soggetto, SHALL disattivarla.

#### Scenario: Codice di una modalità usata
- **WHEN** si cambia il codice di una modalità già usata in una fattura
- **THEN** il sistema risponde 409

#### Scenario: Eliminazione
- **WHEN** si elimina una modalità usata da un fornitore
- **THEN** è disattivata e resta su quel fornitore
