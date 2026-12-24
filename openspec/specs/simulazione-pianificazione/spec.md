# simulazione-pianificazione Specification

## Purpose

Proposta automatica dei lavori di una settimana, da rivedere e confermare.

## Requirements

### Requirement: Proposta settimanale
Su richiesta di Amministratore o Ufficio il sistema SHALL proporre, senza salvare, i lavori di una settimana rispettando capienza, date e
precedenze. A parità di dati la proposta MUST essere la stessa.

#### Scenario: Fase lunga
- **WHEN** una fase ha 20 ore residue e Luca, preferito, è libero 8 ore al giorno
- **THEN** la proposta è 8 ore lunedì, 8 martedì e 4 mercoledì

#### Scenario: Precedenza tra fasi
- **GIVEN** "Montaggio pannelli" viene dopo "Impianto elettrico"
- **WHEN** l'impianto è previsto fino a martedì
- **THEN** il montaggio è proposto da mercoledì

#### Scenario: Scadenze in conflitto
- **WHEN** due fasi contendono le stesse ore
- **THEN** è collocata prima quella con la scadenza più vicina

#### Scenario: Continuità
- **WHEN** Luca e Marco sono ugualmente liberi e Luca ha già lavorato su quel veicolo il giorno prima
- **THEN** la fase è proposta a Luca

#### Scenario: Veicolo non ancora arrivato
- **WHEN** l'arrivo è previsto dopo la settimana
- **THEN** le fasi non sono proposte e il motivo è indicato

### Requirement: Conferma della proposta
L'utente MUST poter escludere singole proposte e confermare le altre in un'unica operazione.

#### Scenario: Dati cambiati
- **WHEN** tra proposta e conferma una fase viene completata
- **THEN** il sistema risponde 409 e non crea nessun lavoro

#### Scenario: Operatore o altra azienda
- **WHEN** un Operatore chiede la simulazione, oppure la conferma contiene una fase di un'altra azienda
- **THEN** il sistema risponde rispettivamente 403 e 400
