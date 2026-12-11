## ADDED Requirements

### Requirement: Logo dell'azienda nell'intestazione
L'intestazione dell'app SHALL mostrare il logo dell'azienda corrente di fianco al suo nome, o di fianco al selettore
se l'utente appartiene a più aziende. Se l'azienda non ha un logo, o il logo non si può caricare, SHALL mostrare
al suo posto il logo attuale dell'app.

#### Scenario: Azienda con logo
- **GIVEN** l'azienda "Verde srl" ha un logo
- **WHEN** Luca, Operatore di "Verde srl", apre l'app
- **THEN** l'intestazione mostra il logo di "Verde srl" a sinistra del nome "Verde srl"

#### Scenario: Azienda senza logo
- **GIVEN** l'azienda non ha caricato un logo
- **WHEN** un Dipendente apre l'app
- **THEN** l'intestazione mostra il logo dell'app di fianco al nome dell'azienda

#### Scenario: Cambio azienda dal selettore
- **GIVEN** l'utente appartiene all'azienda A, con logo, e all'azienda B, senza logo
- **WHEN** passa dall'azienda A all'azienda B con il selettore
- **THEN** l'intestazione sostituisce il logo di A con il logo dell'app

#### Scenario: Logo aggiornato
- **WHEN** l'Amministratore carica un nuovo logo dalle impostazioni
- **THEN** l'intestazione mostra il nuovo logo senza dover riaprire l'app

#### Scenario: Logo offline
- **GIVEN** l'app ha già mostrato il logo dell'azienda
- **WHEN** l'utente riapre l'app senza connessione
- **THEN** l'intestazione mostra ancora il logo dell'azienda

#### Scenario: Logo non scaricabile
- **WHEN** il download del logo fallisce e l'app non ne ha una copia locale
- **THEN** l'intestazione mostra il logo dell'app e nessun messaggio di errore
