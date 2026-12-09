## ADDED Requirements

### Requirement: Indirizzo della sede nelle impostazioni
Le impostazioni dell'azienda SHALL includere l'indirizzo della sede (via e civico,
CAP, comune, provincia) con le coordinate ricavate dal servizio geografico.

#### Scenario: Prima configurazione
- **WHEN** l'Amministratore salva l'indirizzo della sede per la prima volta
- **THEN** le impostazioni mostrano l'indirizzo con l'indicazione "Posizione trovata" e un'anteprima sulla mappa

#### Scenario: Sede non trovata
- **WHEN** il servizio geografico non trova l'indirizzo della sede
- **THEN** il sistema salva l'indirizzo senza coordinate e mostra "Posizione non trovata"
