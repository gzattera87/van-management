# pianificazione-lavori Specification

## Purpose
Pianificazione dei lavori dei dipendenti: l'Amministratore assegna a uno o più dipendenti un lavoro presso un cliente in una data, il dipendente lo ritrova nella propria agenda e lo trasforma in intervento con un tocco.

## Requirements

### Requirement: Creazione di un lavoro pianificato
L'Amministratore MUST poter creare un lavoro pianificato con data, ora di inizio
facoltativa (senza ora è un lavoro di giornata intera), cliente, indirizzo del
cliente, almeno un dipendente assegnato, attività previste facoltative con durata
facoltativa, note e, facoltativamente, la voce della lista lavori da cui nasce,
che MUST essere aperta e dello stesso cliente. La data MAY essere passata, odierna o futura.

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

#### Scenario: Lavoro dalla lista lavori
- **WHEN** l'Amministratore crea a mano un lavoro da 4 h per Luca scegliendo la voce "Rifacimento prato" di Giulia Verdi
- **THEN** il lavoro è collegato alla voce e le ore residue della voce scendono di 4 h

#### Scenario: Voce di un altro cliente o chiusa
- **WHEN** un lavoro indica una voce di un altro cliente, oppure un lavoro nuovo o non ancora collegato indica una voce Chiusa
- **THEN** il sistema risponde 400

#### Scenario: Voce di un'altra azienda
- **WHEN** il lavoro indica una voce della lista lavori di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Collegamento tolto in modifica
- **WHEN** l'Amministratore modifica un lavoro collegato togliendo la voce
- **THEN** le ore del lavoro tornano residue sulla voce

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

#### Scenario: Passaggio alla vista mensile
- **WHEN** l'Amministratore sceglie "Mese" nella schermata Pianificazione
- **THEN** vede il calendario del mese corrente, da lunedì a domenica, con per ogni giorno il numero di lavori non annullati e l'occupazione della giornata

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
dipendente referenziati da almeno un lavoro pianificato o da almeno una voce della
lista lavori.

#### Scenario: Cliente con lavori pianificati
- **WHEN** l'Amministratore elimina un cliente che ha solo lavori pianificati e nessun intervento
- **THEN** il cliente viene disattivato e non cancellato

#### Scenario: Indirizzo usato solo dalla lista lavori
- **WHEN** l'Amministratore elimina un indirizzo usato solo da una voce della lista lavori
- **THEN** l'indirizzo viene disattivato e non cancellato

#### Scenario: Dipendente preferito di una voce
- **WHEN** l'Amministratore elimina un dipendente indicato come preferito in una voce della lista lavori
- **THEN** il dipendente viene disattivato e non cancellato

### Requirement: Vista mensile della pianificazione
La schermata Pianificazione SHALL offrire, oltre alla settimana, una vista mensile
navigabile per mese con un riquadro per giorno (settimane da lunedì, giorni fuori
mese attenuati, oggi evidenziato). I filtri dipendente e cliente MUST valere anche
nel mese. La vista scelta SHALL restare memorizzata sul dispositivo.

#### Scenario: Navigazione tra i mesi
- **WHEN** l'Amministratore, nella vista di dicembre, tocca "mese successivo" e poi "Oggi"
- **THEN** vede prima gennaio e poi di nuovo il mese corrente

#### Scenario: Dal mese al giorno
- **WHEN** l'Amministratore tocca il riquadro di giovedì 17 nella vista mensile
- **THEN** si apre la vista settimanale della settimana che contiene il 17

#### Scenario: Filtro cliente nel mese
- **WHEN** l'Amministratore filtra per il cliente Giulia Verdi nella vista mensile
- **THEN** il numero di lavori di ogni giorno conta solo quelli di Giulia Verdi, mentre l'occupazione resta quella di tutti i lavori

#### Scenario: Vista ricordata
- **WHEN** l'Amministratore sceglie "Mese", esce dalla schermata e ci rientra
- **THEN** la schermata si riapre nella vista mensile

### Requirement: Calcolo dell'occupazione della giornata
Il sistema SHALL calcolare, per ogni dipendente che registra le ore e per ogni
giorno, le ore pianificate e la capienza. Capienza = ore di lavoro al giorno
del dipendente meno le sue assenze del giorno (minimo 0). Ore pianificate = durate
previste dei lavori non annullati assegnati; un lavoro di squadra conta per
ogni assegnato. L'occupazione della squadra è la somma dei dipendenti.

#### Scenario: Giornata parzialmente occupata
- **WHEN** Luca lavora 8 h al giorno e ha giovedì due lavori da 3 h e 2 h
- **THEN** l'occupazione di Luca giovedì è 5 h su 8 h

#### Scenario: Lavoro di squadra
- **WHEN** un lavoro da 3 h è assegnato a Luca e Marco
- **THEN** conta 3 h nell'occupazione di Luca, 3 h in quella di Marco e 6 h in quella della squadra

#### Scenario: Lavoro annullato
- **WHEN** l'Amministratore annulla un lavoro da 4 h di Luca
- **THEN** quelle 4 h non contano più nell'occupazione di Luca

#### Scenario: Assenza a ore
- **WHEN** Marco lavora 8 h al giorno e ha un permesso di 2 h venerdì
- **THEN** la capienza di Marco venerdì è 6 h

#### Scenario: Assenza a giornata intera con lavoro
- **WHEN** Marco ha ferie a giornata intera lunedì e un lavoro pianificato da 3 h
- **THEN** la capienza di Marco lunedì è 0 h e la sua occupazione è oltre la capienza

#### Scenario: Lavoro di giornata intera senza durate
- **WHEN** Luca lavora 8 h al giorno e ha martedì un lavoro senza ora e senza durate previste e un permesso di 2 h
- **THEN** il lavoro occupa tutte le 6 h di capienza residua di Luca e l'occupazione è segnalata come stima

#### Scenario: Lavoro con ora senza durate
- **WHEN** Luca ha un lavoro alle 8:00 senza durate previste
- **THEN** il lavoro vale 1 h nell'occupazione di Luca e l'occupazione è segnalata come stima

#### Scenario: Dipendente part-time
- **WHEN** Ahmed ha 4 ore di lavoro al giorno e un lavoro pianificato da 4 h mercoledì
- **THEN** l'occupazione di Ahmed mercoledì è 4 h su 4 h

#### Scenario: Ore del dipendente cambiate
- **WHEN** l'Amministratore porta le ore di lavoro al giorno di Luca da 8 a 6
- **THEN** la capienza di Luca senza assenze diventa 6 h in tutte le date mostrate, anche passate, e quella degli altri dipendenti non cambia

#### Scenario: Ore giornaliere dell'azienda
- **WHEN** l'Amministratore cambia le ore giornaliere dell'azienda nelle Impostazioni
- **THEN** la capienza dei dipendenti non cambia

#### Scenario: Squadra del giorno
- **WHEN** l'azienda ha 4 dipendenti che registrano le ore da 8 h al giorno, uno dei quali in ferie a giornata intera
- **THEN** la capienza della squadra in quel giorno è 24 h

### Requirement: Indicatore di occupazione
La pianificazione SHALL mostrare l'occupazione come "ore pianificate / capienza"
con una barra e un livello: Libera (0), Parziale (sotto il 90%), Piena (dal 90%
al 100%), Oltre (sopra il 100%, o ore pianificate con capienza 0). Il livello
MUST essere leggibile anche senza colori (testo delle ore e segno di stima).

#### Scenario: Griglia settimanale
- **WHEN** l'Amministratore guarda la settimana su schermo largo
- **THEN** ogni cella dipendente × giorno mostra l'occupazione di quel dipendente e ogni intestazione di giorno quella della squadra

#### Scenario: Elenco sul telefono
- **WHEN** l'Amministratore guarda la settimana sul telefono
- **THEN** l'intestazione di ogni giorno mostra l'occupazione della squadra e, sotto, quella di ogni dipendente con lavori o assenze in quel giorno

#### Scenario: Weekend senza lavori
- **WHEN** sabato non ci sono lavori pianificati e domenica c'è un lavoro da 3 h di Luca
- **THEN** sabato non mostra l'indicatore e domenica mostra l'occupazione con 3 h pianificate

#### Scenario: Mese con filtro dipendente
- **WHEN** l'Amministratore filtra per Luca nella vista mensile
- **THEN** ogni giorno mostra l'occupazione di Luca invece di quella della squadra

#### Scenario: Giornata oltre la capienza
- **WHEN** Luca ha giovedì lavori per 10 h su 8 h di capienza
- **THEN** l'indicatore di Luca giovedì è nel livello Oltre e mostra "10/8 h"

#### Scenario: Giornata quasi piena
- **WHEN** Luca ha 7,5 h pianificate su 8 h
- **THEN** l'indicatore di Luca è nel livello Piena

#### Scenario: Stima
- **WHEN** l'occupazione comprende almeno un lavoro senza durate previste
- **THEN** l'indicatore mostra il segno di stima e la spiegazione al passaggio o al tocco

### Requirement: API dell'occupazione
Il sistema SHALL esporre l'occupazione per giorno e dipendente in un intervallo
di al massimo 62 giorni, solo all'Amministratore dell'azienda, senza importi.

#### Scenario: Intervallo troppo lungo
- **WHEN** l'Amministratore chiede l'occupazione dal 1 gennaio al 31 marzo
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/occupazione`
- **THEN** il sistema risponde 403

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama l'occupazione di quell'azienda
- **THEN** il sistema risponde 404

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore chiede l'occupazione con il `dipendenteId` di un dipendente di un'altra azienda
- **THEN** la risposta non contiene dati di quel dipendente né dei lavori o delle assenze dell'altra azienda

#### Scenario: Nessun importo
- **WHEN** l'Amministratore riceve l'occupazione
- **THEN** la risposta contiene solo date, dipendenti, minuti e indicazioni di stima e assenza, senza tariffe, costi né importi

### Requirement: Spostamento di un lavoro su un altro giorno o un altro dipendente
L'Amministratore MUST poter spostare in un'unica operazione un lavoro pianificato
su un'altra data e/o sostituire uno dei suoi assegnati con un altro dipendente.
Il cambio di data vale per l'intero lavoro e per tutti gli assegnati; la
sostituzione lascia invariati gli altri assegnati. Ogni altro dato del lavoro
(ora, cliente, indirizzo, attività, note, voce della lista lavori) MUST restare
invariato.

#### Scenario: Cambio di giorno
- **WHEN** l'Amministratore sposta il lavoro di giovedì 12 dicembre di Luca e Marco a venerdì 13
- **THEN** il lavoro ha data venerdì 13 per entrambi, con la stessa ora e le stesse attività

#### Scenario: Cambio di dipendente
- **WHEN** l'Amministratore sposta da Luca ad Anna il lavoro di giovedì assegnato a Luca e Marco
- **THEN** il lavoro resta giovedì ed è assegnato ad Anna e Marco

#### Scenario: Cambio di giorno e di dipendente insieme
- **WHEN** l'Amministratore sposta da Luca ad Anna e a venerdì il lavoro di giovedì di Luca
- **THEN** il lavoro è di Anna venerdì e non compare più nell'agenda di Luca

#### Scenario: Lavoro collegato alla lista lavori
- **WHEN** l'Amministratore sposta di giorno un lavoro collegato alla voce "Rifacimento prato"
- **THEN** il lavoro resta collegato alla voce e le ore residue della voce non cambiano

#### Scenario: Destinazione uguale all'origine
- **WHEN** l'Amministratore sposta un lavoro sulla stessa data e sullo stesso dipendente
- **THEN** il sistema risponde con il lavoro invariato e non invia notifiche

#### Scenario: Notifiche ai dipendenti
- **WHEN** l'Amministratore sposta da Luca ad Anna e a venerdì un lavoro futuro di Luca e Marco
- **THEN** Luca riceve l'avviso di lavoro tolto, Anna quello di lavoro assegnato e Marco quello di lavoro spostato

### Requirement: Lavori e destinazioni non ammessi allo spostamento
Il sistema MUST rifiutare lo spostamento di un lavoro Annullato o con almeno un
intervento collegato (409), di un dipendente di origine non più assegnato al
lavoro (409) e verso un dipendente già assegnato al lavoro (409). Il dipendente
di destinazione MUST essere attivo, registrare le ore e appartenere all'azienda
(altrimenti 400).

#### Scenario: Lavoro annullato
- **WHEN** l'Amministratore prova a spostare un lavoro Annullato
- **THEN** il sistema risponde 409

#### Scenario: Lavoro già svolto da qualcuno
- **WHEN** l'Amministratore prova a spostare un lavoro di cui Luca ha già registrato l'intervento collegato
- **THEN** il sistema risponde 409 e il lavoro resta invariato

#### Scenario: Vista non aggiornata
- **WHEN** l'Amministratore sposta da Luca ad Anna un lavoro da cui nel frattempo Luca è stato tolto
- **THEN** il sistema risponde 409 e il lavoro resta invariato

#### Scenario: Destinazione già assegnata
- **WHEN** l'Amministratore sposta da Luca a Marco un lavoro assegnato a Luca e Marco
- **THEN** il sistema risponde 409

#### Scenario: Dipendente che non registra ore
- **WHEN** il dipendente di destinazione è disattivato o ha RegistraOre = false
- **THEN** il sistema risponde 400

#### Scenario: Dipendente di un'altra azienda
- **WHEN** il dipendente di destinazione appartiene a un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Lavoro di un'altra azienda
- **WHEN** l'Amministratore chiede di spostare l'Id di un lavoro di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `POST /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/{id}/sposta`
- **THEN** il sistema risponde 404

#### Scenario: Operatore che sposta
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/{id}/sposta`
- **THEN** il sistema risponde 403

### Requirement: Trascinamento nella griglia settimanale
Su schermo largo l'Amministratore SHALL poter trascinare un lavoro da una cella
dipendente × giorno a un'altra cella della stessa settimana: la riga di
destinazione indica il nuovo dipendente, la colonna la nuova data. Lavori
Annullati o con interventi collegati, le proposte di simulazione e tutta la
griglia durante l'anteprima della simulazione MUST NOT essere trascinabili.

#### Scenario: Trascinamento su un altro giorno
- **WHEN** l'Amministratore trascina il lavoro di Luca dalla cella di giovedì alla cella di Luca di venerdì
- **THEN** il lavoro compare nella cella di Luca di venerdì e l'occupazione di giovedì e venerdì si aggiorna

#### Scenario: Trascinamento su un altro dipendente
- **WHEN** l'Amministratore trascina il lavoro dalla cella di Luca di giovedì alla cella di Anna di giovedì
- **THEN** il lavoro compare nella cella di Anna e non più in quella di Luca

#### Scenario: Cella di un dipendente già assegnato
- **WHEN** l'Amministratore trascina la voce di Luca di un lavoro di Luca e Marco sulla cella di Marco
- **THEN** la cella non accetta il rilascio e il lavoro resta com'era

#### Scenario: Lavoro non trascinabile
- **WHEN** l'Amministratore prova a trascinare un lavoro Annullato o Svolto da almeno un assegnato
- **THEN** il trascinamento non parte e il lavoro si apre ancora con un tocco

#### Scenario: Anteprima della simulazione
- **WHEN** è aperta l'anteprima della simulazione della settimana
- **THEN** né i lavori né le proposte si possono trascinare

#### Scenario: Tocco senza trascinamento
- **WHEN** l'Amministratore tocca un lavoro senza trascinarlo
- **THEN** si apre il modulo del lavoro come oggi

### Requirement: Trascinamento nell'elenco per giorno
Sul telefono l'Amministratore SHALL poter spostare un lavoro su un altro giorno
della settimana mostrata tenendolo premuto e rilasciandolo sul gruppo di quel
giorno o sulla barra dei giorni che compare durante il trascinamento; i
dipendenti assegnati restano invariati. Valgono gli stessi lavori non
trascinabili della griglia.

#### Scenario: Pressione prolungata e rilascio
- **WHEN** l'Amministratore tiene premuto il lavoro di giovedì e lo rilascia sul gruppo di venerdì
- **THEN** il lavoro compare sotto venerdì con gli stessi assegnati

#### Scenario: Giorno fuori schermo
- **WHEN** l'Amministratore trascina il lavoro di lunedì e lo rilascia su "Dom" nella barra dei giorni
- **THEN** il lavoro compare sotto domenica senza dover scorrere l'elenco durante il trascinamento

#### Scenario: Scorrimento dell'elenco
- **WHEN** l'Amministratore scorre l'elenco con un movimento rapido sopra un lavoro
- **THEN** l'elenco scorre e nessun lavoro viene spostato

### Requirement: Conferma e annullamento dello spostamento
Prima di cambiare la data di un lavoro con più assegnati la schermata MUST
chiedere conferma nominando gli altri assegnati. Dopo ogni spostamento riuscito
SHALL mostrare un avviso con l'azione "Annulla", che riporta il lavoro alla data
e al dipendente di prima; se lo spostamento è rifiutato SHALL mostrare il motivo
e ricaricare la settimana.

#### Scenario: Lavoro di squadra spostato di giorno
- **WHEN** l'Amministratore trascina a venerdì la voce di Luca di un lavoro di Luca e Marco
- **THEN** compare la conferma "Il lavoro si sposta anche per Marco" e, annullandola, il lavoro resta giovedì

#### Scenario: Cambio di sola persona in un lavoro di squadra
- **WHEN** l'Amministratore trascina la voce di Luca sulla cella di Anna nello stesso giorno
- **THEN** non compare nessuna conferma e il lavoro passa ad Anna e Marco

#### Scenario: Annulla dopo lo spostamento
- **WHEN** dopo aver spostato il lavoro da Luca giovedì ad Anna venerdì l'Amministratore tocca "Annulla" nell'avviso
- **THEN** il lavoro torna a Luca giovedì

#### Scenario: Spostamento rifiutato
- **WHEN** lo spostamento viene rifiutato perché nel frattempo Luca ha registrato l'intervento collegato
- **THEN** la schermata mostra il motivo e la settimana ricaricata con il lavoro nella posizione originale
