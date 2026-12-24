# scadenzario Specification

## Purpose

Scadenze di incasso e pagamento, pagamenti parziali, solleciti e previsione di cassa.

## Requirements

### Requirement: Incassi e pagamenti
Amministratore e Ufficio MUST poter registrare su una scadenza uno o più pagamenti, fino al suo residuo.

#### Scenario: Incasso parziale
- **WHEN** su una scadenza da 957,60 € si incassano 500,00 €
- **THEN** il residuo è 457,60 € e la scadenza resta aperta

#### Scenario: Oltre il residuo
- **WHEN** si registra un pagamento superiore al residuo
- **THEN** il sistema risponde 409

#### Scenario: Scadenza di una fattura
- **WHEN** si elimina una scadenza nata da una fattura
- **THEN** il sistema risponde 409

#### Scenario: Operatore o altra azienda
- **WHEN** un Operatore apre lo scadenzario, oppure si apre una scadenza di un'altra azienda
- **THEN** il sistema risponde rispettivamente 403 e 404

### Requirement: Scadute e solleciti
Il sistema SHALL evidenziare le scadenze passate e non saldate e proporre il testo di un sollecito.

#### Scenario: Sollecito
- **WHEN** l'Ufficio sceglie "Sollecita" su un incasso scaduto da 12 giorni
- **THEN** si apre un'email con numero di fattura, residuo e IBAN, e la scadenza riporta la data del sollecito

### Requirement: Scadenze libere e ricorrenti
Amministratore e Ufficio MUST poter inserire scadenze senza fattura, anche ripetute ogni mese.

#### Scenario: Affitto
- **WHEN** si inserisce un pagamento di 800,00 € ogni mese fino a dicembre
- **THEN** nascono le singole scadenze mensili

#### Scenario: Importo cambiato
- **WHEN** si aggiornano tutte le successive
- **THEN** cambiano solo quelle non ancora pagate

### Requirement: Compensazione con note di credito
Il sistema SHALL permettere di compensare una nota di credito con una fattura dello stesso soggetto.

#### Scenario: Compensazione
- **WHEN** si compensa una nota di credito da 100,00 € con una fattura da 957,60 €
- **THEN** la nota è chiusa e il residuo della fattura è 857,60 €

### Requirement: Previsione di cassa
Il sistema SHALL mostrare per settimana incassi e pagamenti previsti, partendo dal saldo indicato.

#### Scenario: Scadute comprese
- **WHEN** ci sono incassi scaduti
- **THEN** la previsione li tiene distinti da quelli futuri
