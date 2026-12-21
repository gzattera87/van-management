# Spec Delta

## ADDED Requirements

### Requirement: Ritorno alla Configurazione
La pagina con l'elenco delle unità di misura SHALL mostrare il tasto «Indietro» che riporta
alla Configurazione, come le altre anagrafiche di configurazione.

#### Scenario: Tasto Indietro
- **WHEN** l'Ufficio apre le unità di misura dalla Configurazione e preme «Indietro»
- **THEN** torna alla pagina Configurazione

#### Scenario: Apertura diretta
- **WHEN** l'Ufficio apre l'indirizzo delle unità di misura senza passare dalla Configurazione e preme «Indietro»
- **THEN** va comunque alla pagina Configurazione
