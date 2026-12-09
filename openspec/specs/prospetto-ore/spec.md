# prospetto-ore Specification

## Purpose
Prospetto mensile delle ore per dipendente (ore lavorate e ore di assenza per tipo) ed export Excel per il consulente del lavoro, senza alcun importo.

## Requirements

### Requirement: Prospetto mensile delle ore
L'Amministratore MUST poter vedere per un mese e per ogni dipendente con
RegistraOre della propria azienda una griglia giorno per giorno con ore lavorate e ore di assenza per
tipo, con totali per riga e per colonna. Un'assenza a giornata intera vale le
ore giornaliere impostate dall'azienda (default 8).

#### Scenario: Prospetto di novembre
- **WHEN** l'Amministratore apre il prospetto ore di novembre
- **THEN** vede una riga per dipendente e una colonna per giorno, con i totali di ore lavorate, ferie, permessi, malattia, maltempo

#### Scenario: Operatore sul prospetto
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/prospetto-ore`
- **THEN** il sistema risponde 403

### Requirement: Export per il consulente del lavoro
Il sistema SHALL esportare il prospetto in Excel, un foglio per l'intero mese, senza
alcun importo.

#### Scenario: Export
- **WHEN** l'Amministratore sceglie "Esporta per le paghe" su novembre
- **THEN** riceve `Ore_2026-11.xlsx` con le stesse cifre del prospetto e nessuna colonna di importo
