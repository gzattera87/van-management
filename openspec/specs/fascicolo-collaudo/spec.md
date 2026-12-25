# fascicolo-collaudo Specification

## Purpose

Documenti necessari al collaudo di un allestimento, con modelli configurabili, stato, allegati ed esito.

## Requirements

### Requirement: Modelli di fascicolo
L'Amministratore MUST poter gestire modelli con le voci da raccogliere, obbligatorie o facoltative, e segnarli come confermati.

#### Scenario: Modello non confermato
- **WHEN** si usa un modello iniziale non ancora confermato
- **THEN** il fascicolo mostra "Elenco da confermare con il tecnico"

#### Scenario: Modello modificato
- **WHEN** si aggiunge una voce a un modello
- **THEN** i fascicoli già creati non cambiano

#### Scenario: Ufficio
- **WHEN** un utente Ufficio modifica un modello
- **THEN** il sistema risponde 403

### Requirement: Fascicolo della commessa
Amministratore e Ufficio MUST poter creare un fascicolo da un modello, aggiungere voci e aggiornarne stato, responsabile e scadenza.

#### Scenario: Avanzamento
- **WHEN** 6 voci obbligatorie su 9 sono presenti
- **THEN** la commessa mostra 6 su 9 ed elenca le tre mancanti

#### Scenario: Voce non applicabile
- **WHEN** l'impianto gas non c'è e la voce è segnata come non applicabile
- **THEN** non conta tra quelle mancanti

#### Scenario: Secondo fascicolo
- **WHEN** si crea un secondo fascicolo per la stessa commessa
- **THEN** il sistema risponde 409

#### Scenario: Consegna con documenti mancanti
- **WHEN** si consegna la commessa con voci obbligatorie mancanti
- **THEN** il sistema chiede conferma elencandole

#### Scenario: Operatore o altra azienda
- **WHEN** un Operatore apre un fascicolo, oppure si apre quello di un'altra azienda
- **THEN** il sistema risponde rispettivamente 403 e 404

### Requirement: Allegati
Amministratore e Ufficio MUST poter allegare a una voce PDF e immagini fino a 10 MB, collegare foto della commessa e scaricare tutto in un archivio.

#### Scenario: Formato non ammesso
- **WHEN** si allega un eseguibile rinominato in `.pdf`
- **THEN** il sistema risponde 400

#### Scenario: Archivio completo
- **WHEN** si scarica il fascicolo
- **THEN** l'archivio contiene gli allegati, ordinati per voce

### Requirement: Esito del collaudo
Amministratore e Ufficio MUST poter registrare data, esito e protocollo.

#### Scenario: Da integrare
- **WHEN** l'esito è "Da integrare" con una nota
- **THEN** il fascicolo torna tra quelli incompleti
