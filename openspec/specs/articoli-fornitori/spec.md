# articoli-fornitori Specification

## Purpose

Codici, prezzi di acquisto e tempi di consegna degli articoli per ciascun fornitore.

## Requirements

### Requirement: Fornitori di un articolo
Amministratore e Ufficio MUST poter associare a un articolo uno o più fornitori con codice,
prezzo di acquisto e giorni di consegna; al massimo uno SHALL essere il preferito.

#### Scenario: Nuovo preferito
- **WHEN** si imposta come preferito un secondo fornitore
- **THEN** il primo smette di esserlo

#### Scenario: Ricerca per codice del fornitore
- **WHEN** si cerca un articolo con il codice usato dal fornitore
- **THEN** l'articolo compare nei risultati

#### Scenario: Soggetto non fornitore
- **WHEN** si associa un soggetto che non è fornitore, o di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Prezzo di acquisto e costo
- **WHEN** si aggiorna il prezzo del fornitore preferito
- **THEN** l'app propone di aggiornare il costo dell'articolo, senza farlo da sola

#### Scenario: Operatore
- **WHEN** un Operatore chiede i fornitori di un articolo
- **THEN** il sistema risponde 403
