# lavori-officina Specification

## Purpose

Commesse e fasi viste da chi lavora in officina, senza alcun importo.

## Requirements

### Requirement: Elenco dei lavori in officina
L'area Officina SHALL mostrare le commesse non consegnate né annullate, con veicolo, titolo, date
previste, note per l'officina e avanzamento delle fasi.

#### Scenario: Apertura dell'area Officina
- **WHEN** un Operatore apre l'app
- **THEN** vede la scheda "Lavori", con prima le commesse in lavorazione ordinate per consegna prevista

#### Scenario: Nessun importo
- **WHEN** un Operatore legge elenco e dettaglio delle commesse
- **THEN** la risposta non contiene prezzi, costi, ricavi, acconti né note interne

#### Scenario: Commessa consegnata
- **WHEN** un Operatore chiede una commessa consegnata o annullata
- **THEN** il sistema risponde 404

#### Scenario: Altra azienda
- **WHEN** un Operatore chiede una commessa di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Avanzamento delle fasi dall'officina
Ogni dipendente attivo MUST poter segnare una fase come in corso o fatta, e riportarla indietro.

#### Scenario: Fase finita
- **WHEN** Luca segna come fatta la fase "Impianto elettrico"
- **THEN** la commessa mostra chi l'ha chiusa e quando

#### Scenario: Prima fase iniziata
- **WHEN** si segna in corso la prima fase di una commessa DaIniziare che ha un veicolo
- **THEN** la commessa passa a InLavorazione

#### Scenario: Commessa completata
- **WHEN** un Operatore cambia una fase di una commessa Completata
- **THEN** il sistema risponde 409
