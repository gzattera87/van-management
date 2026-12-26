## MODIFIED Requirements

### Requirement: Promemoria delle ore
Nei giorni lavorativi, all'orario impostato, il sistema SHALL ricordare di registrare le ore a chi non ha ore né assenze, al massimo una volta
al giorno. Ciascuno MUST poterlo disattivare. Un collaboratore SHALL riceverlo solo se quel giorno ha un lavoro pianificato.

#### Scenario: Ore già registrate
- **WHEN** Luca ha già registrato ore oggi
- **THEN** non riceve il promemoria

#### Scenario: Promemoria disattivato
- **WHEN** Marco ha disattivato i promemoria
- **THEN** non lo riceve

#### Scenario: Collaboratore non previsto
- **WHEN** Paolo, collaboratore, oggi non ha lavori pianificati
- **THEN** non riceve il promemoria

#### Scenario: Collaboratore previsto
- **WHEN** Paolo oggi ha un lavoro pianificato e non ha registrato ore
- **THEN** riceve il promemoria
