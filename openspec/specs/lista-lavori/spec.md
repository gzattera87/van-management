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
Il sistema SHALL calcolare per ogni voce le ore pianificate come somma, sui lavori pianificati non
annullati collegati alla voce, delle durate previste moltiplicate per il numero di assegnati, e le ore
residue come stima meno ore pianificate (minimo 0). Lo stato SHALL essere Da pianificare (0 h
pianificate), In parte pianificato (residuo > 0) o Pianificato (residuo 0), se la voce non è Chiusa.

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

### Requirement: Modifica, chiusura ed eliminazione di una voce
L'Amministratore MUST poter modificare ogni campo di una voce (il cliente solo se nessun lavoro
pianificato è collegato), chiuderla (non compare più tra i lavori
da pianificare né nella simulazione) e riaprirla. MUST poter eliminare una voce solo se nessun lavoro
pianificato è collegato.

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
- **WHEN** l'Amministratore riapre una voce Chiusa
- **THEN** la voce riprende lo stato calcolato dall'avanzamento

#### Scenario: Eliminazione di una voce usata
- **WHEN** l'Amministratore elimina una voce con almeno un lavoro pianificato collegato, anche annullato
- **THEN** il sistema risponde 409 e suggerisce di chiuderla

#### Scenario: Eliminazione di una voce non usata
- **WHEN** l'Amministratore elimina una voce senza lavori collegati
- **THEN** la voce viene cancellata

### Requirement: Consultazione della lista lavori
L'Amministratore SHALL vedere la lista lavori nella schermata Pianificazione, con per ogni voce
descrizione, cliente, indirizzo, dipendente preferito, date, stima, ore pianificate, ore residue e
stato, ordinata per data "entro il" (senza data in fondo), filtrabile per stato, cliente e dipendente
preferito. Per default SHALL mostrare le voci non chiuse.

#### Scenario: Ordine per scadenza
- **WHEN** la lista ha voci entro il 18 dicembre, entro il 23 dicembre e senza scadenza
- **THEN** l'ordine è 18 dicembre, 23 dicembre, senza scadenza

#### Scenario: Scadenza superata
- **WHEN** una voce con ore residue ha la data "entro il" già passata
- **THEN** la lista la segnala come "Scaduta"

#### Scenario: Voci chiuse
- **WHEN** l'Amministratore sceglie il filtro "Chiuse"
- **THEN** vede solo le voci chiuse
