# lookup-anagrafiche Specification

## Purpose

Permette all'Amministratore di creare una nuova voce di anagrafica direttamente dal campo di scelta di un modulo, senza abbandonarlo né perdere i dati già inseriti.

## Requirements

### Requirement: Creazione in linea di una voce di anagrafica
Ogni campo di scelta collegato a un'anagrafica SHALL offrire all'Amministratore l'opzione «+ Nuovo…» che apre, sopra il modulo in corso, la modale di creazione della relativa anagrafica. Al salvataggio la nuova voce SHALL comparire tra le opzioni del campo ed essere selezionata; gli altri campi del modulo SHALL mantenere i valori inseriti.

#### Scenario: Nuova attività creata e selezionata
- **GIVEN** l'Amministratore sta compilando un rapportino con cliente, durata e mezzo già scelti
- **WHEN** nel campo Attività di una riga sceglie «+ Nuovo…» e salva l'attività "Potatura siepi"
- **THEN** la modale di creazione si chiude, "Potatura siepi" è selezionata nella riga e cliente, durata e mezzo restano invariati

#### Scenario: Creazione annullata
- **WHEN** l'Amministratore sceglie «+ Nuovo…» e poi annulla la modale
- **THEN** il campo riprende il valore che aveva prima e nessuna anagrafica viene creata

#### Scenario: Errore di salvataggio
- **WHEN** il salvataggio della nuova voce fallisce (es. nome già usato nell'azienda)
- **THEN** l'errore è mostrato nella modale di creazione, che resta aperta, e il modulo sottostante non cambia

### Requirement: Copertura dei lookup di anagrafica
La creazione in linea SHALL essere presente nei campi: rapportino (cliente, indirizzo, attività, attrezzatura o materiale, mezzo, chip rapide di attività e attrezzature), lavoro da fare e lavoro pianificato (cliente, indirizzo, attività), modale Attrezzatura (unità di misura) e modale Canone (attività comprese). Non SHALL comparire nei campi che scelgono dipendenti, voci della lista lavori, valori fissi né nei filtri degli elenchi.

#### Scenario: Campo dipendente senza creazione
- **WHEN** l'Amministratore apre il campo «Preferito» di un lavoro da fare
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Filtro senza creazione
- **WHEN** l'Amministratore apre il filtro «Cliente» della pianificazione o degli interventi del mese
- **THEN** non è presente l'opzione «+ Nuovo…»

#### Scenario: Attrezzatura senza voci disponibili
- **GIVEN** l'azienda non ha attrezzature attive non ancora aggiunte al rapportino
- **WHEN** l'Amministratore compila un rapportino
- **THEN** il campo «Aggiungi» attrezzatura o materiale è comunque presente con la sola opzione «+ Nuovo…»

### Requirement: Nuovo cliente dalla ricerca
Nella ricerca del cliente l'Amministratore SHALL trovare in fondo ai risultati la voce «+ Nuovo cliente», che apre la modale del nuovo cliente con il testo cercato proposto come nome. Al salvataggio il cliente SHALL risultare scelto nel modulo con il suo indirizzo.

#### Scenario: Cliente non trovato
- **WHEN** l'Amministratore cerca "Bar Centrale", non trova risultati, sceglie «+ Nuovo cliente» e salva con nome e indirizzo
- **THEN** il nuovo cliente "Bar Centrale" è scelto nel rapportino con il suo indirizzo

#### Scenario: Nuovo indirizzo per il cliente scelto
- **GIVEN** nel rapportino è scelto un cliente esistente
- **WHEN** l'Amministratore sceglie «+ Nuovo…» nel campo Indirizzo e salva un nuovo indirizzo
- **THEN** il nuovo indirizzo è aggiunto al cliente e selezionato nel rapportino

### Requirement: Nuova voce disponibile in tutto il modulo
La voce creata in linea SHALL appartenere all'azienda corrente ed essere attiva, e SHALL comparire subito anche negli altri campi dello stesso tipo dello stesso modulo e nei moduli aperti in seguito, anche senza rete.

#### Scenario: Più righe di attività
- **WHEN** nel rapportino l'Amministratore crea una nuova attività dalla prima riga
- **THEN** la nuova attività è selezionata nella prima riga e compare anche tra le opzioni delle altre righe

#### Scenario: Voce creata e poi offline
- **GIVEN** l'Amministratore ha creato in linea il mezzo "Furgone 3"
- **WHEN** più tardi, senza rete, apre un nuovo rapportino
- **THEN** "Furgone 3" è tra i mezzi selezionabili

### Requirement: Creazione riservata all'Amministratore
L'opzione «+ Nuovo…» SHALL essere mostrata solo a chi è Amministratore dell'azienda corrente; l'Operatore SHALL vedere i campi di scelta senza di essa. La creazione SHALL usare le API amministrative esistenti, che restano vietate all'Operatore.

#### Scenario: Operatore nel rapportino
- **WHEN** un Operatore compila un rapportino
- **THEN** nei campi cliente, indirizzo, attività, attrezzatura e mezzo e tra le chip rapide non è presente alcuna opzione di creazione

#### Scenario: Operatore sull'API di creazione
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/tipi-attivita`
- **THEN** il sistema risponde 403 e nessuna attività viene creata

### Requirement: Isolamento tra aziende della voce creata
La voce creata in linea SHALL essere creata nell'azienda corrente del modulo e non SHALL essere visibile né selezionabile nelle altre aziende dell'utente.

#### Scenario: Utente Amministratore di due aziende
- **GIVEN** un utente è Amministratore delle aziende A e B
- **WHEN** crea in linea il cliente "Villa Rossi" mentre lavora nell'azienda A e poi passa all'azienda B
- **THEN** "Villa Rossi" non compare tra i clienti dell'azienda B

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente dell'azienda A chiama `POST /api/v1/aziende/{A}/admin/clienti`
- **THEN** il sistema risponde 404

### Requirement: Creazione non disponibile offline
Senza connessione la scelta di «+ Nuovo…» SHALL non aprire la modale e SHALL mostrare «Serve la connessione», lasciando il campo invariato, perché la creazione di anagrafiche richiede il server.

#### Scenario: Offline
- **GIVEN** il dispositivo è offline
- **WHEN** l'Amministratore sceglie «+ Nuovo…» nel campo Attività del rapportino
- **THEN** compare «Serve la connessione», il campo resta invariato e le attività già in cache restano selezionabili
