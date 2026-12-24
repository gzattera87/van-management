# cruscotto Specification

## Purpose

Indicatori sulle commesse in corso e sui risultati, secondo il ruolo.

## Requirements

### Requirement: Situazione delle commesse
Amministratore e Ufficio SHALL vedere commesse per stato, ritardi sulla consegna, ore previste ed effettive e residuo da fatturare.

#### Scenario: Commessa in ritardo
- **WHEN** la consegna prevista è passata e la commessa non è completata
- **THEN** compare tra quelle in ritardo, con i giorni

#### Scenario: Consegnata e non fatturata
- **WHEN** una commessa consegnata ha un residuo da fatturare
- **THEN** compare in evidenza con l'importo

#### Scenario: Operatore
- **WHEN** un Operatore chiede il cruscotto
- **THEN** il sistema risponde 403

### Requirement: Risultati per periodo
L'Amministratore SHALL vedere per un intervallo di date margini per commessa e tipo e scostamento delle ore per lavorazione.

#### Scenario: Lavorazione sottostimata
- **WHEN** nel periodo l'impianto elettrico ha 600 minuti previsti e 750 effettivi
- **THEN** il cruscotto mostra uno scostamento del +25%

#### Scenario: Dati provvisori
- **WHEN** una commessa non ha il consuntivo chiuso
- **THEN** il suo margine è indicato come provvisorio

#### Scenario: Ufficio
- **WHEN** un utente Ufficio chiede i risultati per periodo
- **THEN** il sistema risponde 403

#### Scenario: Solo la propria azienda
- **WHEN** l'Amministratore dell'azienda A apre i risultati
- **THEN** gli indicatori considerano solo i dati di A
