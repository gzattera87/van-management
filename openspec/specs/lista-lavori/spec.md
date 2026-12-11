# lista-lavori Specification

## Purpose
Lista dei lavori da fare dell'azienda, ciascuno con cliente, indirizzo, stima in ore-persona, finestra di
date e dipendente preferito, da cui l'Amministratore e la simulazione ricavano i lavori pianificati.

## Requirements

### Requirement: Creazione di una voce della lista lavori
L'Amministratore MUST poter creare una voce della lista lavori con tipo di attività, descrizione,
cliente, indirizzo del cliente, stima dell'effort in ore-persona (maggiore di 0 e multipla del passo di
arrotondamento dell'azienda), e facoltativamente dipendente preferito, data "non prima del", data
"entro il" e note. La voce nasce nello stato Da pianificare.

#### Scenario: Voce completa
- **WHEN** l'Amministratore crea "Rifacimento prato" per Giulia Verdi · Villa, stima 20 h, preferito Luca, non prima del 14 dicembre, entro il 23 dicembre
- **THEN** il sistema salva la voce Da pianificare con 0 h pianificate e 20 h residue

#### Scenario: Voce minima
- **WHEN** l'Amministratore crea una voce con solo tipo di attività, descrizione, cliente, indirizzo e stima 3 h
- **THEN** il sistema salva la voce senza dipendente preferito né date

#### Scenario: Stima non valida
- **WHEN** la stima è 0 oppure non è multipla del passo di arrotondamento
- **THEN** il sistema risponde 400

#### Scenario: Date invertite
- **WHEN** la data "entro il" è precedente alla data "non prima del"
- **THEN** il sistema risponde 400

#### Scenario: Indirizzo di un altro cliente
- **WHEN** l'indirizzo indicato non appartiene al cliente indicato
- **THEN** il sistema risponde 400

#### Scenario: Dipendente preferito che non registra ore
- **WHEN** il dipendente preferito è disattivato o ha RegistraOre = false
- **THEN** il sistema risponde 400

#### Scenario: Riferimento a un'altra azienda
- **WHEN** il cliente, l'indirizzo, il tipo di attività o il dipendente preferito appartengono a un'altra azienda
- **THEN** il sistema risponde 400

### Requirement: Accesso alla lista lavori
La lista lavori MUST essere disponibile solo all'Amministratore dell'azienda, sotto le rotte
amministrative dell'azienda.

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/lista-lavori`
- **THEN** il sistema risponde 403

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama la lista lavori di quell'azienda
- **THEN** il sistema risponde 404

#### Scenario: Voce di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A chiede, modifica o elimina l'id di una voce dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Nessun importo
- **WHEN** l'Amministratore riceve la lista lavori
- **THEN** la risposta non contiene tariffe, costi né importi

### Requirement: Avanzamento di una voce
Il sistema SHALL calcolare per ogni voce le ore pianificate (durate previste dei lavori collegati non
annullati, per ogni assegnato senza intervento collegato) e le ore residue: stima − pianificate −
registrate, con le registrate al massimo pari alla stima e minimo 0. Se la voce non è Chiusa né
Parziale, lo stato SHALL essere Da pianificare (nessuna ora pianificata né registrata), In parte
pianificato (residuo > 0) o Pianificato (residuo 0).

#### Scenario: Voce in parte pianificata
- **WHEN** la voce da 20 h ha un lavoro pianificato collegato da 8 h assegnato a Luca
- **THEN** la voce ha 8 h pianificate, 12 h residue ed è In parte pianificato

#### Scenario: Lavoro di squadra collegato
- **WHEN** alla voce da 20 h è collegato un lavoro da 4 h assegnato a Luca e Marco
- **THEN** la voce ha 8 h pianificate

#### Scenario: Pianificato oltre la stima
- **WHEN** i lavori collegati alla voce da 20 h sommano 24 h
- **THEN** la voce ha 0 h residue, è Pianificato e la lista segnala 4 h oltre la stima

#### Scenario: Lavoro collegato annullato
- **WHEN** l'Amministratore annulla un lavoro collegato da 8 h
- **THEN** le 8 h tornano residue sulla voce

#### Scenario: Lavoro collegato senza durate
- **WHEN** alla voce è collegato un lavoro pianificato senza durate previste
- **THEN** quel lavoro non aggiunge ore pianificate e la voce mostra il segno di stima

#### Scenario: Assegnazione svolta
- **WHEN** in modalità Parziale la voce da 20 h ha un lavoro collegato da 4 h assegnato a Luca e Marco e Luca registra un intervento di 5 h
- **THEN** la voce ha 4 h pianificate (Marco), 5 h registrate e 11 h residue

#### Scenario: Voce riaperta con ore registrate
- **WHEN** in modalità Totale l'Amministratore riapre una voce da 20 h con 6 h registrate e nessun altro lavoro collegato
- **THEN** la voce è In parte pianificato con 14 h residue

### Requirement: Modifica, chiusura ed eliminazione di una voce
L'Amministratore MUST poter modificare ogni campo di una voce (il cliente solo se nessun lavoro
pianificato è collegato), chiuderla a mano (non compare più tra i lavori da pianificare né nella
simulazione), anche se Parziale, e riaprirla. Riaprire una voce chiusa dalle ore registrate SHALL tenerla
aperta finché non viene richiusa a mano. MUST poter eliminare una voce solo se nessun lavoro pianificato
è collegato.

#### Scenario: Stima aumentata
- **WHEN** l'Amministratore porta la stima di una voce Pianificato da 20 h a 28 h
- **THEN** la voce torna In parte pianificato con 8 h residue

#### Scenario: Cambio cliente di una voce usata
- **WHEN** l'Amministratore cambia il cliente di una voce con almeno un lavoro pianificato collegato
- **THEN** il sistema risponde 400 e la voce non cambia

#### Scenario: Chiusura con ore residue
- **WHEN** l'Amministratore chiude una voce con 4 h residue
- **THEN** la voce è Chiusa e la simulazione non la considera

#### Scenario: Riapertura
- **WHEN** l'Amministratore riapre una voce chiusa a mano senza ore registrate
- **THEN** la voce riprende lo stato calcolato dall'avanzamento

#### Scenario: Riapertura di una voce chiusa dalle ore registrate
- **WHEN** in modalità Totale l'Amministratore riapre una voce chiusa dalle ore registrate e poi Luca registra un altro intervento collegato
- **THEN** la voce resta aperta con lo stato calcolato dall'avanzamento finché l'Amministratore non la chiude a mano

#### Scenario: Chiusura a mano di una voce riaperta
- **WHEN** l'Amministratore chiude a mano una voce che aveva riaperto
- **THEN** la voce è Chiusa e una successiva riapertura la riporta aperta

#### Scenario: Eliminazione di una voce usata
- **WHEN** l'Amministratore elimina una voce con almeno un lavoro pianificato collegato, anche annullato
- **THEN** il sistema risponde 409 e suggerisce di chiuderla

#### Scenario: Eliminazione di una voce non usata
- **WHEN** l'Amministratore elimina una voce senza lavori collegati
- **THEN** la voce viene cancellata

#### Scenario: Operatore che chiude o riapre
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/lista-lavori/{id}/riapri`
- **THEN** il sistema risponde 403 e la voce non cambia

### Requirement: Consultazione della lista lavori
L'Amministratore SHALL vedere la lista lavori nella schermata Pianificazione, con per ogni voce
descrizione, cliente, indirizzo, dipendente preferito, date, stima, ore pianificate, ore registrate, ore
residue e stato (con l'indicazione se la chiusura viene dalle ore registrate), ordinata per data "entro
il" (senza data in fondo), filtrabile per stato (Aperte, Parziali, Chiuse, Tutte), cliente e dipendente
preferito. Per default SHALL mostrare le voci non chiuse.

#### Scenario: Ordine per scadenza
- **WHEN** la lista ha voci entro il 18 dicembre, entro il 23 dicembre e senza scadenza
- **THEN** l'ordine è 18 dicembre, 23 dicembre, senza scadenza

#### Scenario: Scadenza superata
- **WHEN** una voce con ore residue ha la data "entro il" già passata
- **THEN** la lista la segnala come "Scaduta"

#### Scenario: Voci chiuse
- **WHEN** l'Amministratore sceglie il filtro "Chiuse"
- **THEN** vede solo le voci chiuse, a mano o dalle ore registrate

#### Scenario: Voci parziali
- **WHEN** l'Amministratore sceglie il filtro "Parziali"
- **THEN** vede solo le voci Parziali, che compaiono anche nel filtro predefinito delle voci aperte

#### Scenario: Chiusa dalle ore registrate
- **WHEN** la lista mostra una voce chiusa dalle ore registrate
- **THEN** la voce indica "Chiusa · ore registrate" con le ore registrate sulla stima

#### Scenario: Nessun importo
- **WHEN** l'Amministratore riceve la lista lavori con le ore registrate
- **THEN** la risposta contiene solo minuti e non tariffe, costi né importi degli interventi

### Requirement: Ore registrate di una voce
Il sistema SHALL calcolare per ogni voce le ore registrate come somma delle durate degli interventi
collegati ai lavori pianificati della voce, anche se il lavoro è stato poi annullato. Un intervento non
collegato a un lavoro della voce MUST NOT contare, anche se dello stesso cliente.

#### Scenario: Intervento registrato da un lavoro collegato
- **WHEN** Luca registra con "Registra" l'intervento di 6 h del lavoro collegato alla voce "Rifacimento prato"
- **THEN** la voce ha 6 h registrate

#### Scenario: Lavoro di squadra svolto da entrambi
- **WHEN** Luca registra 4 h e Marco conferma la proposta registrando 3 h sullo stesso lavoro collegato
- **THEN** la voce ha 7 h registrate

#### Scenario: Intervento non collegato
- **WHEN** Luca registra un intervento per Giulia Verdi senza partire da un lavoro collegato alla voce
- **THEN** le ore registrate della voce non cambiano

#### Scenario: Intervento eliminato o spostato
- **WHEN** l'intervento collegato viene eliminato, oppure modificato passando a un altro dipendente o cliente
- **THEN** le sue ore non contano più tra le registrate della voce

#### Scenario: Intervento modificato nella durata
- **WHEN** l'intervento collegato di 6 h viene corretto a 5 h
- **THEN** la voce ha 5 h registrate

#### Scenario: Interventi di un'altra azienda
- **WHEN** un dipendente dell'azienda B registra interventi
- **THEN** le ore registrate delle voci dell'azienda A non cambiano

### Requirement: Chiusura automatica in modalità totale
Se l'azienda usa la modalità di chiusura Totale, una voce con almeno un'ora registrata SHALL risultare
Chiusa, qualunque sia la stima, salvo che l'Amministratore l'abbia riaperta a mano. La chiusura dalle
ore registrate MUST essere ricalcolata a ogni lettura e MUST essere distinguibile dalla chiusura manuale.

#### Scenario: Una sola ora su una stima di 20
- **WHEN** in modalità Totale Luca registra 1 h dal lavoro collegato alla voce da 20 h
- **THEN** la voce è Chiusa, indicata come chiusa dalle ore registrate, e non compare tra le voci aperte

#### Scenario: Intervento eliminato
- **WHEN** l'unico intervento collegato a una voce chiusa dalle ore registrate viene eliminato
- **THEN** la voce torna allo stato calcolato dall'avanzamento

#### Scenario: Nuovo lavoro collegato a una voce chiusa dalle ore registrate
- **WHEN** l'Amministratore crea un lavoro pianificato indicando una voce chiusa dalle ore registrate
- **THEN** il sistema risponde 400 come per una voce chiusa a mano

#### Scenario: Altri lavori già collegati
- **WHEN** una voce si chiude dalle ore registrate e ha ancora un lavoro collegato non svolto
- **THEN** il lavoro resta pianificato e collegato e il dipendente può ancora registrarlo

### Requirement: Stato Parziale in modalità parziale
Se l'azienda usa la modalità di chiusura Parziale, una voce SHALL risultare Chiusa quando le ore
registrate raggiungono la stima, e Parziale quando ha ore registrate ma meno della stima. Le ore
registrate oltre la stima MUST contare al massimo quanto la stima. Una voce Parziale resta aperta.

#### Scenario: Ore registrate inferiori alla stima
- **WHEN** in modalità Parziale sono registrate 6 h su una voce da 20 h
- **THEN** la voce è Parziale con 6 h registrate e resta tra le voci aperte

#### Scenario: Ore registrate pari alla stima
- **WHEN** in modalità Parziale le ore registrate di una voce da 20 h arrivano a 20 h
- **THEN** la voce è Chiusa, indicata come chiusa dalle ore registrate

#### Scenario: Ore registrate oltre la stima
- **WHEN** in modalità Parziale sono registrate 24 h su una voce da 20 h
- **THEN** la voce è Chiusa, ha 0 h residue e la lista segnala 4 h oltre la stima

#### Scenario: Stima aumentata su una voce chiusa dalle ore
- **WHEN** in modalità Parziale l'Amministratore porta da 20 h a 28 h la stima di una voce con 20 h registrate
- **THEN** la voce torna Parziale con 8 h residue

#### Scenario: Chiusura a mano di una voce Parziale
- **WHEN** l'Amministratore chiude una voce Parziale con 14 h residue
- **THEN** la voce è Chiusa e la simulazione non la considera

### Requirement: Cambio della modalità di chiusura
Il cambio della modalità di chiusura nelle impostazioni SHALL valere subito per tutte le voci
dell'azienda non chiuse a mano, comprese quelle con interventi registrati prima del cambio.

#### Scenario: Da Parziale a Totale
- **WHEN** l'azienda ha una voce Parziale con 6 h registrate su 20 h e passa alla modalità Totale
- **THEN** la voce risulta Chiusa dalle ore registrate

#### Scenario: Da Totale a Parziale
- **WHEN** l'azienda ha una voce chiusa dalle ore registrate con 6 h su 20 h e passa alla modalità Parziale
- **THEN** la voce risulta Parziale con 14 h residue

#### Scenario: Voce chiusa a mano
- **WHEN** l'azienda cambia modalità e ha una voce chiusa a mano
- **THEN** la voce resta Chiusa
