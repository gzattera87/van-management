# aliquote-iva Specification

## Purpose
Aliquote IVA configurabili, con natura e riferimento normativo per le operazioni senza imposta.

## Requirements

### Requirement: Aliquote IVA
L'Amministratore MUST poter gestire le aliquote con codice, descrizione, percentuale, natura e
riferimento normativo. Una sola aliquota attiva SHALL essere la predefinita.

#### Scenario: Aliquota senza imposta
- **WHEN** si salva un'aliquota allo 0% senza natura
- **THEN** il sistema risponde 400 sul campo `natura`

#### Scenario: Cambio della predefinita
- **WHEN** si imposta come predefinita un'altra aliquota
- **THEN** la precedente smette di esserlo e i nuovi articoli propongono la nuova

#### Scenario: Ufficio che modifica
- **WHEN** un utente Ufficio crea un'aliquota
- **THEN** il sistema risponde 403

#### Scenario: Aliquota di un'altra azienda
- **WHEN** si modifica l'aliquota di un'altra azienda
- **THEN** il sistema risponde 404
