# assenze Specification

## Purpose

Assenze dei dipendenti, per il prospetto ore e per la capienza della pianificazione.

## Requirements

### Requirement: Registrazione delle assenze
Un dipendente con RegistraOre MUST poter registrare per sé ferie, permessi, malattia, infortunio o altro, a giornata intera
o a ore, anche nel futuro. L'Amministratore MUST poterlo fare per tutti.
Per un Collaboratore il solo tipo ammesso SHALL essere Altro, mostrato come "Indisponibile".

#### Scenario: Ferie di più giorni
- **WHEN** Luca registra ferie dal 22/12 al 31/12
- **THEN** il sistema crea un'assenza per ogni giorno lavorativo non festivo

#### Scenario: Permesso a ore
- **WHEN** Luca registra un permesso di 2 ore e lavora 6 ore nello stesso giorno
- **THEN** entrambi sono salvati

#### Scenario: Giornata intera con ore lavorate
- **WHEN** si registrano ore in un giorno di assenza intera
- **THEN** il sistema salva e segnala la sovrapposizione

#### Scenario: Assenza di un collega
- **WHEN** un Operatore legge o modifica l'assenza di un collega
- **THEN** il sistema risponde 404

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore registra un'assenza per un dipendente di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Indisponibilità di un collaboratore
- **WHEN** Paolo, collaboratore, si segna indisponibile per venerdì
- **THEN** la sua capienza di venerdì è zero e l'Ufficio lo vede "Assente"

#### Scenario: Ferie di un collaboratore
- **WHEN** si registrano ferie, permesso, malattia o infortunio per un collaboratore
- **THEN** il sistema risponde 400 sul campo `tipo`

### Requirement: Riservatezza del tipo di assenza
Il tipo e la nota di un'assenza SHALL essere visibili solo all'interessato e all'Amministratore.

#### Scenario: Ufficio
- **WHEN** l'Ufficio vede la disponibilità delle persone
- **THEN** la risposta indica solo "Assente" e le ore, mai il tipo
