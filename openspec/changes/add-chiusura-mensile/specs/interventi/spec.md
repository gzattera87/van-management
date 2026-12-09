## ADDED Requirements

### Requirement: Modificabilità legata allo stato del mese
La creazione, la modifica e l'eliminazione di un intervento SHALL rispettare lo
stato del mese della sua data e, in caso di spostamento di data, anche lo stato
del mese di destinazione.

#### Scenario: Spostamento verso un mese chiuso
- **WHEN** l'Amministratore sposta la data di un intervento da dicembre (aperto) a novembre (chiuso)
- **THEN** il sistema risponde 409
