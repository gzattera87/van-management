# Spec Delta

## MODIFIED Requirements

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
