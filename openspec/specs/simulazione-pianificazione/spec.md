# simulazione-pianificazione Specification

## Purpose
Proposta automatica dei lavori pianificati di una settimana a partire dalla lista lavori, tenendo conto
di capienza, scadenze, dipendenti preferiti e posizione dei clienti, da rivedere e confermare.

## Requirements

### Requirement: Calcolo della proposta settimanale
Su richiesta dell'Amministratore il sistema SHALL calcolare, senza salvare nulla, una proposta per una
settimana: un insieme di proposte (voce, giorno, dipendente, minuti, ora di inizio) nei giorni da lunedì
a venerdì non passati, per le voci aperte con ore residue, assegnate ai dipendenti attivi che registrano
le ore. A parità di dati la proposta MUST essere sempre la stessa.

#### Scenario: Settimana da pianificare
- **WHEN** l'Amministratore chiede la simulazione della settimana dal 14 al 18 dicembre con tre voci aperte
- **THEN** il sistema restituisce le proposte, le voci non collocate e l'occupazione risultante, e nessun lavoro pianificato viene creato

#### Scenario: Settimana in corso
- **WHEN** l'Amministratore simula giovedì la settimana corrente
- **THEN** le proposte cadono solo giovedì e venerdì

#### Scenario: Settimana passata
- **WHEN** l'Amministratore simula una settimana il cui venerdì è già passato
- **THEN** il sistema risponde 400

#### Scenario: Weekend escluso
- **WHEN** l'Amministratore simula una settimana con capienza libera sabato
- **THEN** nessuna proposta cade di sabato o di domenica

#### Scenario: Voci chiuse o pianificate
- **WHEN** una voce è Chiusa, a mano o dalle ore registrate, o ha 0 h residue
- **THEN** la simulazione non la propone

#### Scenario: Voce Parziale
- **WHEN** in modalità Parziale una voce da 20 h ha 6 h registrate e nessun lavoro collegato ancora da svolgere
- **THEN** la simulazione propone al massimo le 14 h residue

#### Scenario: Stessi dati
- **WHEN** l'Amministratore lancia due volte la simulazione senza modifiche nel frattempo
- **THEN** le due proposte sono identiche

#### Scenario: Anagrafica disattivata
- **WHEN** il cliente, l'indirizzo o il tipo di attività di una voce aperta è disattivato
- **THEN** la voce non riceve proposte e compare tra le non collocate con il motivo "Cliente, indirizzo o attività disattivati"

#### Scenario: Residuo inferiore al passo
- **WHEN** dopo l'aumento del passo di arrotondamento a una voce restano meno minuti del passo
- **THEN** quei minuti compaiono tra le non collocate con il motivo "Residuo inferiore al passo di arrotondamento"

### Requirement: Rispetto della capienza
Il sistema MUST NOT proporre, per un dipendente in un giorno, più minuti della sua capienza residua:
ore di lavoro al giorno meno assenze meno ore dei lavori già pianificati, calcolate come l'occupazione.
Ogni proposta MUST durare almeno 1 h (o il residuo della voce, se minore) e un multiplo del passo di
arrotondamento.

#### Scenario: Giornata già in parte occupata
- **WHEN** Luca lavora 8 h e martedì ha già un lavoro pianificato da 3 h
- **THEN** le proposte di Luca martedì sommano al massimo 5 h

#### Scenario: Ferie
- **WHEN** Marco ha ferie a giornata intera mercoledì
- **THEN** non c'è nessuna proposta per Marco mercoledì

#### Scenario: Ritaglio troppo piccolo
- **WHEN** a Luca restano 30 minuti liberi venerdì e la voce da collocare ha 6 h residue
- **THEN** la simulazione non propone a Luca un lavoro da 30 minuti venerdì

#### Scenario: Dipendente che non registra ore
- **WHEN** un dipendente è disattivato o ha RegistraOre = false
- **THEN** non riceve proposte

### Requirement: Frazionamento delle voci
Una voce con ore residue maggiori della capienza disponibile SHALL essere spezzata su più giorni e/o più
dipendenti. Le proposte di una stessa voce MUST NOT superarne le ore residue e SHOULD restare allo
stesso dipendente in giorni consecutivi quando la capienza lo permette.

#### Scenario: Voce di più giorni
- **WHEN** la voce "Rifacimento prato" ha 20 h residue, preferito Luca da 8 h al giorno libero tutta la settimana
- **THEN** la simulazione propone a Luca 8 h lunedì, 8 h martedì e 4 h mercoledì

#### Scenario: Voce divisa tra due dipendenti
- **WHEN** una voce da 12 h deve finire entro martedì e Luca ha solo 8 h libere lunedì e martedì
- **THEN** la simulazione propone le ore restanti a un altro dipendente con capienza entro martedì

### Requirement: Date limite e priorità
Il sistema MUST NOT proporre una voce prima della sua data "non prima del" né dopo la sua data "entro
il". Le voci SHALL essere collocate in ordine di urgenza: prima quelle con scadenza più vicina (le
scadute per prime), poi quelle senza scadenza.

#### Scenario: Inizio dopo la settimana
- **WHEN** una voce ha "non prima del" il lunedì successivo
- **THEN** la voce compare tra le non collocate con il motivo "Inizio dopo la settimana"

#### Scenario: Inizio a metà settimana
- **WHEN** una voce ha "non prima del" mercoledì
- **THEN** le sue proposte cadono da mercoledì in poi

#### Scenario: Capienza contesa
- **WHEN** due voci contendono la stessa capienza, una entro mercoledì e una senza scadenza
- **THEN** la voce entro mercoledì viene collocata per prima

#### Scenario: Scadenza non rispettabile
- **WHEN** le ore residue di una voce non entrano nella capienza disponibile entro la sua data "entro il"
- **THEN** le ore collocabili sono proposte e le restanti compaiono tra le non collocate con il motivo "Capienza insufficiente entro la scadenza"

#### Scenario: Voce scaduta
- **WHEN** una voce ha la data "entro il" già passata
- **THEN** la simulazione la colloca per prima e segnala la proposta come "Scaduta"

### Requirement: Dipendente preferito
Il sistema SHALL proporre una voce al suo dipendente preferito finché ha capienza utile nei giorni
ammessi; solo per le ore che non vi entrano SHALL proporre altri dipendenti. Le voci senza preferito
SHALL andare al dipendente con capienza nella stessa zona dei suoi altri lavori del giorno.

#### Scenario: Preferito libero
- **WHEN** la voce ha preferito Marco e Marco ha capienza
- **THEN** la voce è proposta a Marco

#### Scenario: Preferito in ferie
- **WHEN** la voce ha preferito Marco, in ferie tutta la settimana
- **THEN** la voce è proposta a un altro dipendente e la proposta segnala "Non al preferito"

### Requirement: Raggruppamento per zona
Il sistema SHALL comporre la giornata di ogni dipendente con voci vicine tra loro, usando la distanza in
linea d'aria tra le coordinate degli indirizzi, e SHALL ordinarle come un giro che parte dalla sede.
Il calcolo MUST NOT chiamare il servizio geografico.

#### Scenario: Due zone
- **WHEN** ci sono quattro voci da 4 h, due a Monza e due a Lecco, e Luca e Marco liberi lunedì da 8 h
- **THEN** la simulazione propone a un dipendente le due voci di Monza e all'altro le due di Lecco, non una per zona a ciascuno

#### Scenario: Ordine del giro
- **WHEN** Luca ha due proposte lo stesso giorno
- **THEN** la prima è quella più vicina alla sede e l'ora di inizio della seconda è l'ora di fine della prima

#### Scenario: Ora di inizio della giornata
- **WHEN** l'Amministratore simula con l'ora di inizio predefinita e Luca ha la giornata libera
- **THEN** la prima proposta di Luca inizia alle 8:00

#### Scenario: Indirizzo senza coordinate
- **WHEN** l'indirizzo di una voce non ha coordinate
- **THEN** la voce è proposta senza criterio di zona, in coda al giro, e la proposta segnala "Posizione sconosciuta"

#### Scenario: Nessuna chiamata a pagamento
- **WHEN** l'Amministratore lancia la simulazione
- **THEN** il servizio geografico non viene chiamato

### Requirement: Anteprima della proposta
La vista settimanale SHALL offrire "Simula settimana" all'Amministratore e mostrare la proposta come
anteprima, distinta dai lavori esistenti, con l'occupazione risultante, le segnalazioni e le voci non
collocate con il motivo. L'Amministratore MUST poter escludere e reincludere singole proposte e
scartare l'anteprima.

#### Scenario: Anteprima nella griglia
- **WHEN** l'Amministratore tocca "Simula settimana"
- **THEN** la griglia mostra le proposte marcate come "Proposta" accanto ai lavori già pianificati e l'occupazione aggiornata

#### Scenario: Esclusione di una proposta
- **WHEN** l'Amministratore esclude una proposta da 4 h di Luca lunedì
- **THEN** l'occupazione di Luca lunedì scende di 4 h e la proposta non verrà creata alla conferma

#### Scenario: Scarta
- **WHEN** l'Amministratore tocca "Scarta"
- **THEN** l'anteprima sparisce e non è stato salvato nulla

#### Scenario: Nessuna voce da pianificare
- **WHEN** la simulazione non produce proposte
- **THEN** l'app mostra "Nessun lavoro da proporre per questa settimana" con le eventuali voci non collocate

### Requirement: Conferma della proposta
Alla conferma il sistema SHALL creare in un'unica operazione un lavoro pianificato per ogni proposta
inclusa, collegato alla voce, con data, ora di inizio, cliente, indirizzo e note della voce, il
dipendente proposto e un'attività prevista del tipo e della descrizione della voce con i minuti proposti.
Se una proposta non è più valida il sistema MUST rifiutare l'intera conferma.

#### Scenario: Conferma
- **WHEN** l'Amministratore conferma una proposta con 5 proposte incluse e 1 esclusa
- **THEN** il sistema crea 5 lavori Pianificati collegati alle voci, che compaiono nella pianificazione e nelle agende e si modificano come gli altri

#### Scenario: Voce cambiata nel frattempo
- **WHEN** tra simulazione e conferma una voce è stata chiusa o le sue ore residue sono scese sotto i minuti proposti
- **THEN** il sistema risponde 409, non crea nessun lavoro e l'app invita a rilanciare la simulazione

#### Scenario: Voce chiusa dalle ore registrate nel frattempo
- **WHEN** tra simulazione e conferma un dipendente registra l'intervento di un lavoro collegato e, in modalità Totale, la voce si chiude
- **THEN** il sistema risponde 409 e non crea nessun lavoro

#### Scenario: Anagrafica disattivata nel frattempo
- **WHEN** tra simulazione e conferma il cliente, l'indirizzo o il tipo di attività di una voce è stato disattivato
- **THEN** il sistema risponde 409 e non crea nessun lavoro

#### Scenario: Proposta manomessa
- **WHEN** la conferma contiene una proposta fuori dalle date della voce, con minuti non multipli del passo o con un dipendente che non registra ore
- **THEN** il sistema risponde 400 e non crea nessun lavoro

### Requirement: Accesso alla simulazione
Simulazione e conferma MUST essere disponibili solo all'Amministratore dell'azienda e MUST usare solo
voci, dipendenti, assenze e lavori dell'azienda corrente.

#### Scenario: Operatore
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/simulazione`
- **THEN** il sistema risponde 403

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama la simulazione di quell'azienda
- **THEN** il sistema risponde 404

#### Scenario: Riferimento a un'altra azienda nella conferma
- **WHEN** la conferma contiene una voce o un dipendente di un'altra azienda
- **THEN** il sistema risponde 400 e non crea nessun lavoro

#### Scenario: Nessun importo
- **WHEN** l'Amministratore riceve la proposta
- **THEN** la risposta non contiene tariffe, costi né importi
