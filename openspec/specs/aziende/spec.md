# aziende Specification

## Purpose
Modello multi-azienda: appartenenza dei dati a un'azienda, rotte con azienda esplicita, azienda corrente nell'app, creazione e disattivazione di aziende da parte del gestore della piattaforma.

## Requirements

### Requirement: Dati appartenenti a un'azienda
Ogni dato di dominio MUST appartenere a una e una sola Azienda. Le API di dominio
SHALL indicare l'azienda nella rotta `/api/v1/aziende/{aziendaId}/...` e SHALL
operare solo sui dati di quell'azienda.

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente chiama una rotta sotto `/api/v1/aziende/{aziendaId}/` di un'azienda in cui non è Dipendente attivo
- **THEN** il sistema risponde 404

#### Scenario: Dipendente disattivato
- **WHEN** un Dipendente disattivato chiama le rotte della sua azienda
- **THEN** il sistema risponde 404 entro al massimo 60 secondi dalla disattivazione
- **AND** se l'utente non ha altre aziende l'app mostra "Il tuo account non è abilitato"

#### Scenario: Dati di un'altra azienda invisibili
- **WHEN** un Amministratore dell'azienda A legge un elenco qualsiasi della propria azienda
- **THEN** la risposta non contiene alcun dato dell'azienda B, anche se gli Id sono noti

#### Scenario: Riferimento a un'entità di un'altra azienda
- **WHEN** una richiesta nell'azienda A indica l'Id di un'entità dell'azienda B
- **THEN** il sistema risponde 400 come se l'entità non esistesse

### Requirement: Azienda corrente nell'app
L'app SHALL lavorare sempre su un'azienda corrente; se l'utente appartiene a più
aziende SHALL mostrare un selettore nell'intestazione, altrimenti SHALL nasconderlo.

#### Scenario: Un'azienda sola
- **WHEN** l'utente appartiene a una sola azienda
- **THEN** l'app non mostra il selettore

#### Scenario: Cambio azienda
- **WHEN** l'utente sceglie un'altra azienda dal selettore
- **THEN** l'app ricarica le schede con i dati e il ruolo che ha in quell'azienda

### Requirement: Creazione di nuove aziende
Un Gestore della piattaforma MUST poter creare un'azienda indicando ragione sociale
e nome, cognome ed email del primo Amministratore; il sistema SHALL creare l'azienda
con le impostazioni predefinite e il Dipendente Amministratore non ancora collegato.

#### Scenario: Nuova azienda cliente della piattaforma
- **WHEN** il Gestore crea "Giardini Rossi srl" con amministratore `anna@giardinirossi.it`
- **THEN** l'azienda esiste con i dati iniziali (attività e attrezzature di esempio quando presenti)
- **AND** al primo accesso di Anna l'app le mostra "Giardini Rossi srl" come Amministratore

#### Scenario: Gestore senza accesso ai dati
- **WHEN** il Gestore della piattaforma chiama le rotte di un'azienda in cui non è Dipendente
- **THEN** il sistema risponde 404

#### Scenario: Utente non gestore
- **WHEN** un utente senza GestorePiattaforma chiama `POST /api/v1/piattaforma/aziende`
- **THEN** il sistema risponde 403

#### Scenario: Elenco aziende della piattaforma
- **WHEN** il Gestore chiama `GET /api/v1/piattaforma/aziende`
- **THEN** riceve per ogni azienda id, ragione sociale, attiva, numero di dipendenti attivi e data di creazione, senza altri dati

### Requirement: Disattivazione di un'azienda
Il Gestore della piattaforma MAY disattivare un'azienda; i suoi dipendenti SHALL
ricevere 404 sulle sue rotte finché non viene riattivata, e i dati SHALL restare intatti.

#### Scenario: Azienda disattivata
- **WHEN** il Gestore disattiva "Giardini Rossi srl"
- **THEN** l'azienda non compare più in `/me` per i suoi dipendenti e le sue rotte rispondono 404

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
