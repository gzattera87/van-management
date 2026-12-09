## ADDED Requirements

### Requirement: Giorni coperti da assenza
L'anomalia GiornoSenzaOre MUST NOT essere generata per un giorno in cui il
dipendente ha un'assenza a giornata intera; SHALL essere generata se ha solo
un'assenza a ore e nessun intervento.

#### Scenario: Ferie
- **WHEN** Marco ha Ferie a giornata intera il 12/11 e nessun intervento
- **THEN** le anomalie di novembre non contengono GiornoSenzaOre per Marco il 12/11

#### Scenario: Solo permesso
- **WHEN** Marco ha solo un permesso di 2 h il 13/11 e nessun intervento
- **THEN** le anomalie contengono GiornoSenzaOre per Marco il 13/11
