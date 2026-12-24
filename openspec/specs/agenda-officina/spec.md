# agenda-officina Specification

## Purpose

Agenda personale di chi lavora in officina, nell'app e nel proprio calendario.

## Requirements

### Requirement: Agenda personale
Ogni dipendente con RegistraOre SHALL vedere i propri lavori pianificati, anche senza rete, e MUST poterli trasformare in ore registrate.

#### Scenario: Registrazione con un tocco
- **WHEN** Luca tocca "Registra" sul lavoro di oggi da 4 ore
- **THEN** il modulo si apre con commessa, fase e durata già compilate

#### Scenario: Lavoro di un collega
- **WHEN** un Operatore chiede l'agenda di un collega
- **THEN** riceve solo la propria

#### Scenario: Nessun importo
- **WHEN** un Operatore legge la propria agenda
- **THEN** la risposta non contiene prezzi né costi

### Requirement: Calendario personale
Ogni dipendente SHALL poter ottenere un link privato al proprio calendario, rigenerarlo e aggiungerlo al telefono.

#### Scenario: Lavoro spostato
- **WHEN** un lavoro passa da giovedì a venerdì
- **THEN** l'evento del calendario si sposta senza duplicarsi

#### Scenario: Link rigenerato
- **WHEN** Luca rigenera il link
- **THEN** il vecchio risponde 404

#### Scenario: Dipendente disattivato
- **WHEN** si disattiva Luca
- **THEN** il suo link risponde 404
