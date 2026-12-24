# arrivi-merce Specification

## Purpose

Registrazione della merce arrivata e suoi effetti su magazzino e commesse.

## Requirements

### Requirement: Registrazione degli arrivi
Amministratore e Ufficio MUST poter registrare un arrivo, anche parziale. Il sistema SHALL generare nella stessa operazione i carichi di magazzino e i
costi di commessa.

#### Scenario: Arrivo parziale
- **GIVEN** un ordine di 4 batterie
- **WHEN** si registra l'arrivo di 3
- **THEN** la giacenza aumenta di 3 e l'ordine ne ha 1 in arrivo

#### Scenario: Arrivo completo
- **WHEN** arriva anche l'ultima
- **THEN** l'ordine passa a Chiuso

#### Scenario: Merce per una commessa
- **WHEN** arriva una riga libera legata alla commessa 7/2027
- **THEN** la commessa riceve un costo di acquisto diretto

#### Scenario: Più dell'ordinato
- **WHEN** si registrano 5 batterie su 4 ordinate senza conferma
- **THEN** il sistema risponde 409

### Requirement: Annullamento di un arrivo
Un arrivo errato SHALL essere annullato stornando gli effetti, non modificato.

#### Scenario: Arrivo annullato
- **WHEN** si annulla un arrivo di 3 batterie
- **THEN** la giacenza cala di 3 e le quantità tornano in arrivo

#### Scenario: Consuntivo chiuso
- **WHEN** l'arrivo ha generato costi su una commessa con consuntivo chiuso
- **THEN** il sistema risponde 409

### Requirement: Prezzi di acquisto
Se il prezzo all'arrivo differisce da quello registrato per il fornitore, il sistema SHALL proporre l'aggiornamento.

#### Scenario: Prezzo aumentato
- **WHEN** la batteria arriva a 640,00 € invece di 610,00 €
- **THEN** l'app propone di aggiornare il prezzo del fornitore, senza farlo da sola
