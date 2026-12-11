## MODIFIED Requirements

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

## ADDED Requirements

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
