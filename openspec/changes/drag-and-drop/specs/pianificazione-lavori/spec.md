# Spec Delta

## ADDED Requirements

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
