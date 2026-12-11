# pianificazione-lavori Specification

## Purpose
Pianificazione dei lavori dei dipendenti: l'Amministratore assegna a uno o più dipendenti un lavoro presso un cliente in una data, il dipendente lo ritrova nella propria agenda e lo trasforma in intervento con un tocco.

## Requirements

### Requirement: Creazione di un lavoro pianificato
L'Amministratore MUST poter creare un lavoro pianificato con data, ora di inizio
facoltativa (senza ora è un lavoro di giornata intera), cliente, indirizzo del
cliente, almeno un dipendente assegnato, attività previste facoltative con durata
facoltativa e note. La data MAY essere passata, odierna o futura.

#### Scenario: Lavoro di squadra con orario
- **WHEN** l'Amministratore pianifica per giovedì 12 dicembre alle 8:00 "Potatura siepi" (3 h) da Giulia Verdi · Villa assegnandolo a Luca e Marco
- **THEN** il sistema crea il lavoro in stato Pianificato con due assegnazioni, una per Luca e una per Marco

#### Scenario: Lavoro di giornata intera
- **WHEN** l'Amministratore crea un lavoro senza ora di inizio
- **THEN** il lavoro è salvato come giornata intera

#### Scenario: Nessun dipendente
- **WHEN** l'Amministratore crea un lavoro senza dipendenti assegnati
- **THEN** il sistema risponde 400

#### Scenario: Dipendente che non registra ore
- **WHEN** l'Amministratore assegna un dipendente disattivato o con RegistraOre = false
- **THEN** il sistema risponde 400

#### Scenario: Indirizzo di un altro cliente
- **WHEN** l'indirizzo indicato non appartiene al cliente indicato
- **THEN** il sistema risponde 400

#### Scenario: Durata non multipla del passo
- **WHEN** un'attività prevista ha una durata non multipla dell'arrotondamento dell'azienda
- **THEN** il sistema risponde 400

#### Scenario: Riferimento a un'altra azienda
- **WHEN** il cliente, l'indirizzo, un'attività o un dipendente appartengono a un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama le rotte dei lavori pianificati di quell'azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore che pianifica
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/lavori-pianificati`
- **THEN** il sistema risponde 403

### Requirement: Modifica, spostamento e duplicazione
L'Amministratore MUST poter modificare ogni campo di un lavoro pianificato non
annullato, aggiungere o togliere dipendenti e duplicarlo su un'altra data. Gli
interventi già collegati al lavoro MUST NOT essere modificati.

#### Scenario: Spostamento di data
- **WHEN** l'Amministratore sposta il lavoro di giovedì a venerdì
- **THEN** il lavoro compare venerdì nell'agenda di Luca e Marco e non più giovedì

#### Scenario: Dipendente tolto
- **WHEN** l'Amministratore toglie Marco da un lavoro che Marco non ha ancora svolto
- **THEN** il lavoro scompare dall'agenda di Marco

#### Scenario: Dipendente che ha già svolto il lavoro
- **WHEN** l'Amministratore prova a togliere un dipendente il cui intervento è già collegato al lavoro
- **THEN** il sistema risponde 409

#### Scenario: Duplica
- **WHEN** l'Amministratore duplica il lavoro su martedì successivo
- **THEN** il sistema crea un nuovo lavoro Pianificato con gli stessi dati e dipendenti, data martedì e nessun intervento collegato

### Requirement: Annullamento ed eliminazione
L'Amministratore MUST poter annullare un lavoro pianificato, che resta visibile
come Annullato nella pianificazione e sparisce dalle agende, e MUST poter
eliminare un lavoro senza interventi collegati.

#### Scenario: Annullamento per maltempo
- **WHEN** l'Amministratore annulla il lavoro di giovedì
- **THEN** il lavoro passa ad Annullato e non compare più nell'agenda di Luca e Marco

#### Scenario: Eliminazione di un lavoro svolto
- **WHEN** l'Amministratore elimina un lavoro con almeno un intervento collegato
- **THEN** il sistema risponde 409 e suggerisce di annullarlo

#### Scenario: Modifica di un lavoro annullato
- **WHEN** l'Amministratore prova a modificare un lavoro Annullato
- **THEN** il sistema risponde 409

### Requirement: Vista di pianificazione
L'Amministratore SHALL vedere i lavori pianificati di un intervallo di date
(per default la settimana corrente) raggruppati per dipendente e per giorno, con
cliente, indirizzo, ora e, per ogni dipendente, lo stato Da fare, Svolto o Non
svolto, filtrabili per dipendente e cliente.

#### Scenario: Settimana con lavoro svolto
- **WHEN** Luca ha registrato l'intervento collegato al lavoro di lunedì e Marco no
- **THEN** la vista mostra il lavoro di lunedì come Svolto per Luca e Non svolto per Marco

#### Scenario: Lavoro di oggi non ancora registrato
- **WHEN** l'Amministratore guarda un lavoro di oggi senza intervento collegato
- **THEN** il lavoro è Da fare

#### Scenario: Giornata con assenza
- **WHEN** Marco ha un'assenza a giornata intera in una data in cui ha un lavoro pianificato
- **THEN** la vista segnala il lavoro di Marco con "Assente"

### Requirement: Agenda del dipendente
Il dipendente SHALL vedere nella scheda Oggi i propri lavori pianificati non
annullati della data mostrata, ordinati per ora, e una sezione "Prossimi lavori"
con quelli dei 14 giorni successivi. Per ogni lavoro SHALL vedere cliente,
indirizzo, ora, attività previste, note e colleghi assegnati, senza prezzi.

#### Scenario: Agenda di oggi
- **WHEN** Luca apre la scheda Oggi giovedì
- **THEN** vede "8:00 · Giulia Verdi · Villa — Potatura siepi 3 h · con Marco" con il pulsante "Registra"

#### Scenario: Lavori di un collega
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/agenda`
- **THEN** riceve solo i lavori a cui è assegnato

#### Scenario: Nessun importo
- **WHEN** un Operatore riceve la sua agenda
- **THEN** la risposta non contiene tariffe, costi né importi

#### Scenario: Agenda senza rete
- **WHEN** Luca apre l'app senza rete
- **THEN** vede l'agenda dell'ultima sincronizzazione con l'indicazione dell'ora dei dati

### Requirement: Registrazione dell'intervento da un lavoro pianificato
Il pulsante "Registra" SHALL aprire il modulo di nuovo intervento precompilato con
data del giorno, cliente, indirizzo, attività e durate previste del lavoro, senza
salvare. L'intervento salvato SHALL restare collegato al lavoro, che diventa Svolto
per quel dipendente.

#### Scenario: Registrazione con un tocco
- **WHEN** Luca tocca "Registra" sul lavoro di Giulia Verdi, aggiunge il mezzo e salva
- **THEN** il sistema crea l'intervento di Luca collegato al lavoro e il lavoro risulta Svolto per Luca

#### Scenario: Attività senza durata prevista
- **WHEN** il lavoro ha un'attività prevista senza durata
- **THEN** il modulo propone l'attività con la durata da inserire

#### Scenario: Collegamento a un lavoro non assegnato
- **WHEN** un intervento viene salvato con il `lavoroPianificatoId` di un lavoro a cui il suo dipendente non è assegnato
- **THEN** il sistema risponde 400

#### Scenario: Lavoro già svolto
- **WHEN** il dipendente ha già un intervento collegato a quel lavoro e ne salva un secondo con lo stesso `lavoroPianificatoId`
- **THEN** il sistema risponde 409

#### Scenario: Cliente diverso da quello del lavoro
- **WHEN** un intervento viene salvato con il `lavoroPianificatoId` di un lavoro di un altro cliente
- **THEN** il sistema risponde 400; il modulo non invia il collegamento se il dipendente cambia cliente

#### Scenario: Intervento spostato in modifica
- **WHEN** un intervento collegato viene modificato passando a un altro dipendente o cliente
- **THEN** il collegamento si scioglie e il lavoro torna Da fare (o Non svolto) per il dipendente di prima

#### Scenario: Conferma di una proposta del lavoro di squadra
- **WHEN** Marco conferma la proposta di un intervento che Luca ha registrato da un lavoro assegnato a entrambi
- **THEN** l'intervento di Marco è collegato allo stesso lavoro, che risulta Svolto anche per Marco

#### Scenario: Intervento in coda con un collegamento rifiutato
- **WHEN** un intervento registrato offline viene rifiutato perché il lavoro non è più collegabile
- **THEN** il dipendente può togliere il collegamento e inviarlo come intervento normale

#### Scenario: Intervento eliminato
- **WHEN** Luca elimina l'intervento collegato al lavoro
- **THEN** il lavoro torna Da fare (o Non svolto se la data è passata) per Luca

#### Scenario: Registrazione offline
- **WHEN** Luca registra da un lavoro pianificato senza rete
- **THEN** l'intervento entra nella coda con il collegamento al lavoro e, inviato, il lavoro risulta Svolto

### Requirement: Anagrafiche pianificate non cancellabili
Il sistema MUST disattivare invece di cancellare cliente, indirizzo, attività o
dipendente referenziati da almeno un lavoro pianificato.

#### Scenario: Cliente con lavori pianificati
- **WHEN** l'Amministratore elimina un cliente che ha solo lavori pianificati e nessun intervento
- **THEN** il cliente viene disattivato e non cancellato
