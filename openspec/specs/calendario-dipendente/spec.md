# calendario-dipendente Specification

## Purpose
Portare i lavori pianificati nel calendario personale del dipendente (Google Calendar, iPhone, Outlook) con un feed iCalendar privato a cui iscriversi e con il file .ics del singolo lavoro, così da avere il promemoria senza aprire l'app.

## Requirements

### Requirement: Link privato del calendario
Ogni dipendente con RegistraOre SHALL poter ottenere dal proprio profilo un link
segreto al proprio feed iCalendar, uno per azienda, con i pulsanti "Iscriviti"
(webcal) e "Copia link". Il link MUST essere generato alla prima richiesta e MUST
essere abbastanza lungo e casuale da non essere indovinabile.

#### Scenario: Prima iscrizione
- **WHEN** Luca apre "Collega al calendario" nel profilo e tocca "Iscriviti"
- **THEN** il telefono apre l'app calendario proponendo l'iscrizione a "Lavori · <nome azienda>"

#### Scenario: Utente in due aziende
- **WHEN** un utente dipendente di A e di B chiede il link in ciascuna azienda
- **THEN** riceve due link diversi, ciascuno con i soli lavori di quell'azienda

#### Scenario: Link di un collega
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/calendario`
- **THEN** riceve solo il proprio link, mai quello di un altro dipendente

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `GET /api/v1/aziende/{aziendaId}/calendario`
- **THEN** il sistema risponde 404

### Requirement: Rigenerazione e revoca del link
Il dipendente MUST poter rigenerare il proprio link; l'Amministratore MUST poterlo
revocare per qualunque dipendente. Il link precedente MUST smettere di funzionare
subito. Il link di un dipendente disattivato MUST NOT funzionare.

#### Scenario: Telefono perso
- **WHEN** Luca tocca "Rigenera link"
- **THEN** il vecchio link risponde 404 e Luca riceve un nuovo link a cui iscriversi di nuovo

#### Scenario: Dipendente disattivato
- **WHEN** l'Amministratore disattiva Marco
- **THEN** il feed di Marco risponde 404

#### Scenario: Revoca da parte dell'Amministratore
- **WHEN** l'Amministratore revoca il link di Ahmed
- **THEN** il feed di Ahmed risponde 404 finché Ahmed non ne genera uno nuovo

### Requirement: Feed iCalendar del dipendente
Il feed SHALL essere raggiungibile senza login solo tramite il link segreto e SHALL
restituire un calendario iCalendar (RFC 5545) con i lavori non annullati del
dipendente da 30 giorni prima a 90 giorni dopo la data odierna. Ogni lavoro SHALL
avere un identificativo stabile, così le modifiche aggiornano l'evento esistente.

#### Scenario: Lavoro spostato
- **WHEN** l'Amministratore sposta un lavoro da giovedì a venerdì e il calendario di Luca si aggiorna
- **THEN** l'evento si sposta a venerdì senza duplicarsi

#### Scenario: Lavoro annullato
- **WHEN** l'Amministratore annulla un lavoro e il calendario di Luca si aggiorna
- **THEN** l'evento scompare dal calendario di Luca

#### Scenario: Link inesistente
- **WHEN** qualcuno chiama `GET /calendario/{token}.ics` con un token che non esiste
- **THEN** il sistema risponde 404 senza indicare se il token è mai esistito

#### Scenario: Nessun dato riservato
- **WHEN** il feed viene scaricato
- **THEN** non contiene tariffe, costi, importi né dati di altri dipendenti oltre al nome dei colleghi assegnati allo stesso lavoro

### Requirement: Contenuto dell'evento
Ogni evento SHALL avere come titolo il nome del cliente e l'etichetta
dell'indirizzo, come luogo l'indirizzo completo, come descrizione attività
previste con durata, note e colleghi assegnati, e un avviso prima dell'inizio.
Un lavoro con ora SHALL durare la somma delle durate previste (60 minuti se
assenti); un lavoro senza ora SHALL essere un evento di giornata intera.

#### Scenario: Lavoro con ora
- **WHEN** il lavoro è alle 8:00 con attività previste per 3 h
- **THEN** l'evento va dalle 8:00 alle 11:00 nel fuso orario dell'azienda con un avviso 30 minuti prima

#### Scenario: Lavoro di giornata intera
- **WHEN** il lavoro non ha ora di inizio
- **THEN** l'evento è di giornata intera con un avviso alle 18:00 del giorno prima

#### Scenario: Indirizzo per il navigatore
- **WHEN** Luca tocca il luogo dell'evento nel calendario
- **THEN** il telefono apre le mappe sull'indirizzo completo del cliente

### Requirement: File .ics del singolo lavoro
Il dipendente MUST poter scaricare dall'agenda il file `.ics` di un proprio lavoro
non annullato ("Aggiungi al calendario"), con lo stesso contenuto e lo stesso
identificativo dell'evento del feed.

#### Scenario: Aggiunta di un singolo lavoro
- **WHEN** Marco tocca "Aggiungi al calendario" sul lavoro di venerdì
- **THEN** il telefono apre il file e propone di aggiungere l'evento al calendario

#### Scenario: Lavoro di un collega
- **WHEN** un Operatore chiede il file `.ics` di un lavoro a cui non è assegnato
- **THEN** il sistema risponde 404

#### Scenario: Lavoro annullato
- **WHEN** un dipendente chiede il file `.ics` di un lavoro Annullato
- **THEN** il sistema risponde 404
