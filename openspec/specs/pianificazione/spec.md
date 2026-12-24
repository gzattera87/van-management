# pianificazione Specification

## Purpose

Assegnazione delle fasi a persone e giorni, occupazione delle persone e dei posti in officina.

## Requirements

### Requirement: Lavori pianificati
Amministratore e Ufficio MUST poter assegnare una fase a un dipendente in un giorno, con durata e ora facoltativa, spostarla e toglierla.

#### Scenario: Assegnazione
- **WHEN** l'Ufficio assegna a Luca 4 ore di "Impianto elettrico" per giovedì
- **THEN** il lavoro compare nella griglia e nell'agenda di Luca

#### Scenario: Spostamento
- **WHEN** si trascina il lavoro su venerdì o su Marco
- **THEN** cambiano data o persona e gli interessati ricevono una notifica

#### Scenario: Fase già fatta
- **WHEN** si pianifica una fase Fatta o di una commessa consegnata o annullata
- **THEN** il sistema risponde 409

#### Scenario: Dipendente non valido
- **WHEN** si assegna un dipendente che non registra ore, disattivato o di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Vista non aggiornata
- **WHEN** si sposta un lavoro che un'altra persona ha modificato nel frattempo
- **THEN** il sistema risponde 409

#### Scenario: Operatore
- **WHEN** un Operatore chiama le rotte di pianificazione
- **THEN** il sistema risponde 403

### Requirement: Residuo da pianificare
Il sistema SHALL elencare le fasi con ore residue, cioè previste meno registrate e già pianificate, ordinate per scadenza.

#### Scenario: Fase in parte svolta
- **GIVEN** una fase da 8 ore con 3 registrate e 2 pianificate per domani
- **WHEN** l'Ufficio apre "Da pianificare"
- **THEN** la fase mostra 3 ore residue

#### Scenario: Scadenza superata
- **WHEN** la consegna prevista della commessa è passata e restano ore
- **THEN** la fase compare in cima come "Scaduta"

### Requirement: Occupazione delle persone
Il sistema SHALL mostrare per persona e giorno le ore pianificate rispetto alla capienza, al netto delle assenze.

#### Scenario: Permesso
- **WHEN** Marco lavora 8 ore al giorno e ha un permesso di 3 ore
- **THEN** la sua capienza di quel giorno è 5 ore

#### Scenario: Oltre la capienza
- **WHEN** si assegnano 10 ore a chi ne ha 8
- **THEN** il lavoro è salvato e la giornata risulta oltre la capienza

#### Scenario: Tipo di assenza
- **WHEN** l'Ufficio vede un'assenza nella griglia
- **THEN** legge "Assente" senza il tipo

### Requirement: Posti in officina
Se l'azienda indica quanti veicoli può ospitare, il sistema SHALL mostrare per ogni giorno i posti occupati secondo le date di arrivo e
consegna e segnalare i superamenti.

#### Scenario: Officina piena
- **GIVEN** 3 posti e 3 veicoli presenti fino al 20 marzo
- **WHEN** si prevede un arrivo il 18 marzo
- **THEN** il calendario segnala 4 veicoli su 3 posti dal 18 al 20

#### Scenario: Date mancanti
- **WHEN** una commessa non ha la consegna prevista
- **THEN** compare tra quelle da completare e non è conteggiata
