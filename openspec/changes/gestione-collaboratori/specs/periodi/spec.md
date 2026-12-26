## MODIFIED Requirements

### Requirement: Anomalie e chiusura
La verifica SHALL elencare giorni senza ore, giornate lunghe, ore in giorni di assenza, attività interne elevate e costi orari
mancanti. I costi mancanti MUST bloccare la chiusura; le altre richiedono conferma.
Per un collaboratore il giorno senza ore SHALL essere segnalato solo se aveva un lavoro pianificato e il costo
MUST NOT essere richiesto per le ore comprese in un compenso a corpo.

#### Scenario: Costo orario mancante
- **WHEN** Marco ha ore a marzo e nessun costo orario in vigore
- **THEN** la chiusura di marzo è rifiutata con il nome di Marco

#### Scenario: Giorno coperto da ferie
- **WHEN** Marco ha ferie a giornata intera e nessuna ora
- **THEN** il giorno non è un'anomalia

#### Scenario: Collaboratore non previsto
- **WHEN** Paolo, collaboratore, non ha ore né lavori pianificati per martedì
- **THEN** martedì non è un'anomalia

#### Scenario: Collaboratore atteso
- **WHEN** Paolo aveva un lavoro pianificato per martedì e non ha registrato ore né indisponibilità
- **THEN** martedì è segnalato come giorno senza ore

#### Scenario: Collaboratore solo a corpo
- **WHEN** Paolo non ha una tariffa e tutte le sue ore del mese sono su commesse con un suo compenso a corpo
- **THEN** il mese si può chiudere
