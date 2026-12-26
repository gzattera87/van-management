## ADDED Requirements

### Requirement: Fornitore di un collaboratore
Un soggetto collegato a un collaboratore MUST restare fornitore e MUST NOT essere cancellato.

#### Scenario: Eliminazione
- **WHEN** si elimina un fornitore collegato a un collaboratore
- **THEN** il soggetto è disattivato e il collegamento resta

#### Scenario: Ruolo di fornitore tolto
- **WHEN** si toglie il ruolo di fornitore a un soggetto collegato a un collaboratore
- **THEN** il sistema risponde 409 con il nome del collaboratore
