# inserimento-rapido Specification

## Purpose
Registrazione degli interventi in pochi tocchi: cliente proposto dalla posizione del dispositivo o dai recenti, ripetizione dell'ultima visita, copia di una giornata, scelte rapide per durate, attività, attrezzature e mezzo, bozza automatica del modulo.

## Requirements

### Requirement: Proposta del cliente più vicino
All'apertura del modulo di un nuovo intervento per la data odierna, l'app SHOULD
leggere la posizione del dispositivo e, se esiste un indirizzo attivo dell'azienda corrente entro 300 m,
SHALL preselezionarlo. La posizione MUST NOT essere inviata al server né salvata.

#### Scenario: Dipendente presso un cliente
- **WHEN** Luca apre "+" mentre si trova a 80 m dalla villa di Giulia Verdi
- **THEN** il modulo mostra già "Giulia Verdi · Villa" con la nota "Trovato vicino a te"

#### Scenario: Nessun cliente vicino
- **WHEN** nessun indirizzo è entro 300 m
- **THEN** il modulo mostra i clienti recenti senza preselezione

#### Scenario: Permesso negato
- **WHEN** l'utente nega il permesso di geolocalizzazione
- **THEN** il modulo funziona normalmente e l'app non richiede più il permesso in quella sessione

#### Scenario: Data passata
- **WHEN** il modulo è aperto per una data diversa da oggi
- **THEN** l'app non legge la posizione

### Requirement: Clienti recenti
La ricerca del cliente SHALL mostrare, prima di qualsiasi testo digitato, gli
ultimi 6 indirizzi distinti usati dal dipendente, dal più recente.

#### Scenario: Apertura del selettore cliente
- **WHEN** Luca apre il selettore cliente senza digitare
- **THEN** vede i suoi 6 indirizzi più recenti, poi l'elenco alfabetico

### Requirement: Ripeti l'ultima visita
Scelto un indirizzo, l'app SHALL offrire "Come l'ultima volta" se il dipendente
ha già un intervento in quell'indirizzo; il tocco SHALL precompilare attività,
durate, attrezzature con quantità e mezzo, senza salvare.

#### Scenario: Cliente settimanale
- **WHEN** Luca sceglie "Condominio Le Rose" e tocca "Come l'ultima volta (02/12)"
- **THEN** il modulo si riempie con Tosatura prato 3 h, Soffiatore 1 h, mezzo Furgone Ducato
- **AND** Luca può modificare tutto prima di salvare

#### Scenario: Anagrafica nel frattempo disattivata
- **WHEN** l'ultima visita conteneva un'attrezzatura ora disattivata
- **THEN** l'app la omette e mostra "1 voce non più disponibile è stata tolta"

### Requirement: Copia di una giornata
Il dipendente MUST poter copiare tutti i propri interventi di una data passata su
un'altra data, che SHALL essere creati in un'unica operazione.

#### Scenario: Copia di ieri su oggi
- **WHEN** Luca sceglie nel giorno di ieri "Copia su oggi"
- **THEN** il sistema crea per oggi interventi identici (clienti, attività, durate, attrezzature, mezzo, note escluse)
- **AND** la scheda Oggi li mostra con il totale ore

#### Scenario: Copia non valida
- **WHEN** uno degli interventi da copiare usa un'anagrafica disattivata o la data di destinazione è in un mese non modificabile
- **THEN** il sistema non crea nulla e risponde 400 o 409 indicando il problema

#### Scenario: Suggerimenti per azienda
- **WHEN** un utente dipendente di due aziende apre il modulo nell'azienda B
- **THEN** recenti, frequenti e ultimo mezzo riguardano solo i suoi interventi nell'azienda B

#### Scenario: Copia di interventi altrui
- **WHEN** un Operatore chiede di copiare una data indicando un altro dipendente
- **THEN** il sistema copia solo i suoi interventi

### Requirement: Scelte rapide
Il modulo SHALL offrire chip per le durate 30', 1 h, 2 h, 4 h, 8 h, per le 6
attività e le 6 attrezzature più usate dal dipendente negli ultimi 60 giorni
(o, in mancanza, le prime per ordine di catalogo), e SHALL proporre come mezzo
l'ultimo usato dal dipendente.

#### Scenario: Nuovo dipendente senza storico
- **WHEN** un dipendente senza interventi apre il modulo
- **THEN** i chip mostrano le prime attività e attrezzature secondo l'ordine del catalogo e nessun mezzo è preselezionato

#### Scenario: Chip durata
- **WHEN** Luca tocca il chip "2 h" su una riga di attività
- **THEN** la durata della riga diventa 120 minuti

### Requirement: Bozza automatica
L'app SHALL salvare sul dispositivo il modulo in compilazione a ogni modifica e
SHALL riproporlo alla riapertura finché non viene salvato o scartato.

#### Scenario: App chiusa a metà
- **WHEN** Luca chiude l'app durante la compilazione e la riapre
- **THEN** l'app chiede "Riprendere l'intervento non salvato?" con le scelte Riprendi e Scarta

### Requirement: Aggiunta dalla scheda Oggi
Il pulsante "+" della scheda Oggi SHALL aprire con un solo tocco la schermata di
aggiunta, che MUST avere due schede: "Attività", selezionata all'apertura, con il
modulo di nuovo intervento, e "Ferie o permessi", con il modulo di nuova assenza.
I due moduli MUST restare quelli già in uso, con gli stessi campi e le stesse regole,
per la giornata mostrata in Oggi. Le altre aperture del modulo di intervento MUST NOT
mostrare le schede.

#### Scenario: Registrazione del lavoro
- **WHEN** Luca tocca "+" nella scheda Oggi
- **THEN** si apre subito la schermata di aggiunta sulla scheda "Attività", con il modulo di nuovo intervento per la giornata mostrata

#### Scenario: Ferie o permesso
- **WHEN** Luca tocca "+", sceglie la scheda "Ferie o permessi" e salva "Maltempo, giornata intera"
- **THEN** l'app torna alla scheda Oggi, che mostra "Maltempo" e il messaggio di conferma dell'assenza

#### Scenario: Cambio di scheda senza perdere i dati
- **WHEN** Luca, dopo aver scelto il cliente nella scheda "Attività", passa a "Ferie o permessi" e torna ad "Attività"
- **THEN** il modulo di intervento conserva il cliente scelto

#### Scenario: Apertura da un lavoro pianificato
- **WHEN** Luca tocca "Registra" sulla card di un lavoro pianificato
- **THEN** si apre il modulo di intervento precompilato senza le schede

#### Scenario: Mese non modificabile
- **WHEN** Luca apre la scheda Oggi su una data di un mese in verifica o chiuso
- **THEN** il "+" non è visibile e la schermata di aggiunta non si può aprire

### Requirement: Aggiunta in un giorno futuro
In un giorno futuro il pulsante "+" della scheda Oggi MUST aprire direttamente il modulo di nuova assenza per
quella giornata, con gli stessi campi e le stesse regole, senza la scheda "Attività". Dopo il salvataggio l'app
SHALL tornare sullo stesso giorno futuro con il messaggio di conferma dell'assenza.

#### Scenario: Ferie in un giorno futuro
- **WHEN** Luca, nella scheda Oggi su lunedì prossimo, tocca "+" e salva "Ferie, giornata intera" fino a venerdì prossimo
- **THEN** l'app non mostra la scheda "Attività", salva le ferie e torna su lunedì prossimo, che mostra "Ferie" e il messaggio di conferma

#### Scenario: Annullamento
- **WHEN** Luca, su un giorno futuro, tocca "+" e poi "Annulla"
- **THEN** l'app resta sul giorno futuro senza registrare nulla

### Requirement: Giorni futuri nella scheda Oggi
La scheda Oggi MUST permettere di passare al giorno successivo anche oltre oggi, un giorno alla volta e senza
limite, e di tornare indietro allo stesso modo. Un giorno futuro SHALL mostrare i lavori pianificati e le
assenze del giorno, MUST NOT mostrare il totale ore, l'avviso di giornata vuota, "Registra" sui lavori né le
azioni di copia, e SHALL offrire "Torna a oggi".

#### Scenario: Avanti di qualche giorno
- **WHEN** giovedì Luca tocca tre volte "giorno successivo" nella scheda Oggi
- **THEN** la scheda mostra domenica, con i suoi lavori pianificati e le sue assenze e il pulsante "Torna a oggi"

#### Scenario: Indietro da un giorno futuro
- **WHEN** Luca è su lunedì prossimo e tocca "giorno precedente"
- **THEN** la scheda mostra la domenica precedente, non oggi

#### Scenario: Assenza futura modificabile
- **WHEN** Luca, su un giorno futuro con un permesso di 2 h, tocca la card dell'assenza e porta la durata a 3 h
- **THEN** l'assenza viene salvata con 3 h e la card la mostra aggiornata

#### Scenario: Nessuna registrazione di lavoro nel futuro
- **WHEN** Luca è su un giorno futuro con un lavoro pianificato
- **THEN** la card del lavoro non mostra "Registra" e il menu della giornata non offre "Copia un altro giorno…" né "Copia su oggi"

#### Scenario: Mese futuro non modificabile
- **WHEN** Luca apre un giorno futuro di un mese che l'Amministratore ha messo in verifica
- **THEN** il "+" non è visibile, l'app mostra "Mese chiuso alle modifiche" e le card delle assenze non si aprono in modifica

### Requirement: Scelta della persona nel modulo di aggiunta
Per l'Amministratore il modulo di aggiunta dalla scheda Oggi (schede "Attività" e "Ferie o permessi", e modulo
di assenza nei giorni futuri) MUST mostrare un campo "Persona", preimpostato sulla persona del filtro della
scheda Oggi, con le stesse persone del filtro. Il salvataggio SHALL registrare per la persona scelta. Per
l'Operatore il campo MUST NOT comparire.

#### Scenario: Aggiunta con il filtro su se stesso
- **WHEN** l'Amministratore, con il filtro "Persona" su se stesso, tocca "+"
- **THEN** il campo "Persona" indica lui stesso e il salvataggio registra a suo nome come prima di questa modifica

#### Scenario: Aggiunta con il filtro su un collega
- **WHEN** l'Amministratore, con il filtro su Luca, tocca "+"
- **THEN** il campo "Persona" indica Luca e l'Amministratore può cambiarlo prima di salvare

#### Scenario: Cambio di persona nel modulo
- **WHEN** l'Amministratore, con il filtro su se stesso, tocca "+", sceglie Marco nel campo "Persona" e salva un intervento
- **THEN** l'intervento appartiene a Marco e la scheda Oggi torna sulla stessa giornata con il filtro su Marco

#### Scenario: Ferie per un collega
- **WHEN** l'Amministratore, con il filtro su Luca, tocca "+", sceglie "Ferie o permessi" e salva "Ferie, giornata intera" fino a venerdì
- **THEN** le ferie appartengono a Luca e la scheda Oggi mostra "Ferie" sulla giornata di Luca con il messaggio di conferma

#### Scenario: Assenza futura per un collega
- **WHEN** l'Amministratore, con il filtro su Luca, su lunedì prossimo tocca "+" e salva un permesso di 2 h
- **THEN** si apre direttamente il modulo di assenza con la persona Luca e il permesso appartiene a Luca

#### Scenario: Colleghi presenti con un'altra persona
- **WHEN** nel modulo "Attività" la persona scelta non è l'Amministratore stesso
- **THEN** il modulo non mostra i "colleghi presenti" e non crea proposte

#### Scenario: Persona in modifica
- **WHEN** l'Amministratore apre dalla scheda Oggi un intervento o un'assenza di Luca
- **THEN** il modulo mostra Luca come persona senza permettere di cambiarla

#### Scenario: Modulo dell'Operatore
- **WHEN** un Operatore tocca "+" nella scheda Oggi
- **THEN** il modulo non mostra il campo "Persona" e ciò che salva appartiene sempre a lui, qualunque `dipendenteId` invii il client

#### Scenario: Persona di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A salva dal modulo un intervento o un'assenza con `dipendenteId` di un dipendente dell'azienda B
- **THEN** il sistema risponde 400 sul campo `dipendenteId` e non salva nulla
