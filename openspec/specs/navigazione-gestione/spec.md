# navigazione-gestione Specification

## Purpose

Navigazione dell'area Gestione: menu laterale che si può comprimere per dare al contenuto
tutta la larghezza dello schermo.

## Requirements

### Requirement: Menu laterale comprimibile
Sugli schermi larghi (almeno 992 px) l'area Gestione SHALL mostrare il menu laterale
affiancato al contenuto e permettere di comprimerlo e riaprirlo con un pulsante nella barra
superiore. Compresso, il contenuto SHALL occupare l'intera larghezza.

#### Scenario: Compressione
- **WHEN** l'utente, su uno schermo largo 1280 px, preme il pulsante di compressione del menu
- **THEN** il menu scompare e il contenuto occupa tutta la larghezza

#### Scenario: Riapertura
- **WHEN** con il menu compresso l'utente preme il pulsante di riapertura
- **THEN** il menu torna affiancato al contenuto

#### Scenario: Navigazione con menu compresso
- **WHEN** con il menu compresso l'utente deve cambiare pagina
- **THEN** può aprire il menu a comparsa dalla barra superiore e scegliere una voce

### Requirement: Scelta del menu ricordata
Il sistema SHALL ricordare sul dispositivo se il menu è compresso, per tutte le aziende e
le sessioni successive, senza inviarlo al server.

#### Scenario: Ricarica della pagina
- **WHEN** l'utente comprime il menu e ricarica l'app
- **THEN** il menu resta compresso

### Requirement: Schermi stretti e Officina
Sotto i 992 px e nell'area Officina il menu SHALL restare a comparsa, come ora, senza il
pulsante di compressione.

#### Scenario: Tablet in Officina
- **WHEN** un Operatore apre l'area Officina su un tablet
- **THEN** il menu si apre a comparsa dal pulsante e non compare il pulsante di compressione
