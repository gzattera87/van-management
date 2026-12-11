## MODIFIED Requirements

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
