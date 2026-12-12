# Spec Delta

## ADDED Requirements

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
