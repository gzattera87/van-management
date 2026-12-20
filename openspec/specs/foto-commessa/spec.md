# foto-commessa Specification

## Purpose

Foto delle commesse all'arrivo, in lavorazione e alla consegna, come documentazione del lavoro e dello stato del veicolo.

## Requirements

### Requirement: Raccolta delle foto
Ogni dipendente attivo MUST poter aggiungere foto a una commessa non annullata indicando il momento
(Arrivo, Lavorazione, Consegna, Danno) e, facoltativamente, fase e didascalia.

#### Scenario: Foto prima di chiudere i pannelli
- **WHEN** Luca scatta una foto in Lavorazione sulla fase "Impianto elettrico"
- **THEN** la foto compare nella commessa con autore, data e fase

#### Scenario: Foto grande
- **WHEN** Luca sceglie una foto da 8 MB
- **THEN** l'app la riduce prima dell'invio, con il lato lungo di 1600 px

#### Scenario: Posizione rimossa
- **WHEN** la foto originale contiene le coordinate GPS
- **THEN** il file conservato non le contiene

#### Scenario: File non ammesso
- **WHEN** si invia un PDF rinominato in `.jpg` o un'immagine oltre 2 MB
- **THEN** il sistema risponde 400

#### Scenario: Commessa di un'altra azienda
- **WHEN** si inviano o si leggono foto di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Eliminazione delle foto
L'autore MUST poter eliminare una propria foto entro 24 ore; Amministratore e Ufficio sempre.

#### Scenario: Foto di un collega
- **WHEN** un Operatore elimina la foto di un collega
- **THEN** il sistema risponde 403

#### Scenario: Foto vecchia
- **WHEN** un Operatore elimina una propria foto di due giorni prima
- **THEN** il sistema risponde 403

### Requirement: Spazio occupato
Le Impostazioni SHALL mostrare all'Amministratore lo spazio occupato dalle foto e avvisare oltre 7 GB.

#### Scenario: Soglia superata
- **WHEN** le foto superano 7 GB
- **THEN** le Impostazioni mostrano un avviso con le commesse che occupano di più
