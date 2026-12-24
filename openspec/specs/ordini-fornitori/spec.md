# ordini-fornitori Specification

## Purpose

Calcolo dei materiali da ordinare per commesse e scorte, e ordini ai fornitori con il loro stato.

## Requirements

### Requirement: Cosa ordinare
Il sistema SHALL elencare gli articoli la cui disponibilità, compreso ciò che è in arrivo, non copre commesse aperte e scorta minima, per fornitore
preferito e data di bisogno.

#### Scenario: Calcolo del fabbisogno
- **WHEN** un articolo ha impegnato 5, scorta minima 2, giacenza 3 e 1 in arrivo
- **THEN** la quantità da ordinare è 3

#### Scenario: Senza fornitore
- **WHEN** un articolo da ordinare non ha un fornitore preferito
- **THEN** compare in un gruppo a parte, con l'invito a sceglierlo

### Requirement: Ordini a fornitori
Amministratore e Ufficio MUST poter creare ordini dal fabbisogno o a mano, con righe da articoli o libere, anche legate a una commessa.

#### Scenario: Dal fabbisogno
- **WHEN** l'Ufficio sceglie tre articoli dello stesso fornitore
- **THEN** nasce una bozza con codici, prezzi e quantità già compilati

#### Scenario: Ordine inviato
- **WHEN** si segna l'ordine come inviato
- **THEN** il PDF è conservato e le righe non sono più modificabili

#### Scenario: Soggetto non fornitore
- **WHEN** si indica un soggetto che non è fornitore, o di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Annullamento dopo un arrivo
- **WHEN** si annulla un ordine con un arrivo registrato
- **THEN** il sistema risponde 409 e propone di chiuderlo

#### Scenario: Ordine in ritardo
- **WHEN** la consegna prevista è passata e mancano quantità
- **THEN** l'ordine compare tra quelli in ritardo

#### Scenario: Operatore o altra azienda
- **WHEN** un Operatore apre gli ordini, oppure si apre un ordine di un'altra azienda
- **THEN** il sistema risponde rispettivamente 403 e 404
