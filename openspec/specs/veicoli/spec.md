# veicoli Specification

## Purpose

Veicoli su cui lavora l'officina, con dati tecnici, proprietario corrente e storico dei passaggi.

## Requirements

### Requirement: Anagrafica dei veicoli
Amministratore e Ufficio MUST poter gestire i veicoli con marca, modello, targa o telaio, dati
tecnici, chilometri e proprietario.

#### Scenario: Nuovo veicolo
- **WHEN** l'Ufficio crea un "Fiat Ducato L3H2" con targa "gh 123 kl" di Marco Riva
- **THEN** il veicolo è salvato con targa "GH123KL" e compare nella scheda di Marco Riva

#### Scenario: Né targa né telaio
- **WHEN** si salva un veicolo senza targa e senza telaio
- **THEN** il sistema risponde 400

#### Scenario: Telaio non valido
- **WHEN** si salva un telaio di 17 caratteri che contiene la lettera O
- **THEN** il sistema risponde 400 sul campo `telaio`

#### Scenario: Targa già presente
- **WHEN** si crea un veicolo con la targa di un altro veicolo attivo
- **THEN** il sistema risponde 409 indicando quello esistente

#### Scenario: Masse incoerenti
- **WHEN** la massa in ordine di marcia supera la massa massima
- **THEN** il sistema risponde 400

#### Scenario: Veicolo o proprietario di un'altra azienda
- **WHEN** si apre il veicolo di un'altra azienda, o si indica un proprietario di un'altra azienda
- **THEN** il sistema risponde rispettivamente 404 e 400

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/veicoli`
- **THEN** il sistema risponde 403

### Requirement: Passaggio di proprietà
Il sistema SHALL conservare lo storico dei proprietari con le date; un veicolo di un cliente
SHALL avere un solo proprietario corrente.

#### Scenario: Veicolo venduto
- **WHEN** si registra il passaggio da Marco Riva a Sara Galli dal 10/03/2027
- **THEN** il proprietario corrente è Sara Galli e lo storico mostra entrambi
- **AND** i documenti intestati a Marco Riva non cambiano

#### Scenario: Data precedente all'ultimo passaggio
- **WHEN** si registra un passaggio con data anteriore all'inizio della proprietà corrente
- **THEN** il sistema risponde 400

### Requirement: Veicoli di proprietà dell'azienda non ancora attivi
Il sistema MUST rifiutare la creazione di veicoli di proprietà dell'azienda finché la funzione di
acquisto e rivendita non sarà attivata da una change dedicata.

#### Scenario: Tentativo via API
- **WHEN** si invia un veicolo con proprietà Azienda
- **THEN** il sistema risponde 400 con "Funzione non attiva"

### Requirement: Dati del veicolo per il collaudo
Amministratore e Ufficio MUST poter registrare lunghezza e data di prima immatricolazione del veicolo, entrambe facoltative.

#### Scenario: Lunghezza non plausibile
- **WHEN** si salva una lunghezza di 600 mm o di 20.000 mm
- **THEN** il sistema risponde 400

#### Scenario: Data futura
- **WHEN** la prima immatricolazione è nel futuro
- **THEN** il sistema risponde 400
