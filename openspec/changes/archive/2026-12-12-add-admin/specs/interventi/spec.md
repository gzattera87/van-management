# Spec Delta

## MODIFIED Requirements

### Requirement: Inserimento per conto di un dipendente
L'Amministratore MUST poter registrare un intervento per qualunque dipendente con RegistraOre, anche dalla
scheda Oggi scegliendo la persona nel modulo di aggiunta.

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore indica `dipendenteId` di un dipendente di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Ore dimenticate
- **WHEN** l'Amministratore registra un intervento indicando `dipendenteId` di Luca
- **THEN** l'intervento appartiene a Luca e CreatoDaId è l'Amministratore
- **AND** Luca lo vede nel proprio Storico

#### Scenario: Ore dimenticate dalla scheda Oggi
- **WHEN** l'Amministratore, nella scheda Oggi su ieri con il filtro "Persona" su Luca, tocca "+" e salva un intervento presso "Giulia Verdi"
- **THEN** l'intervento appartiene a Luca e CreatoDaId è l'Amministratore
- **AND** la scheda Oggi torna su ieri, sempre su Luca, e mostra l'intervento nel totale di Luca

## ADDED Requirements

### Requirement: Filtro "Persona" nella scheda Oggi
La scheda Oggi dell'Amministratore SHALL mostrare un filtro "Persona" con i dipendenti attivi dell'azienda che
registrano ore, preimpostato su se stesso. La scelta MUST restare cambiando giorno e tornando dal modulo. Per
l'Operatore il filtro MUST NOT comparire e la scheda mostra sempre e solo i suoi dati.

#### Scenario: Apertura della scheda
- **WHEN** l'Amministratore apre la scheda Oggi
- **THEN** il filtro "Persona" indica lui stesso e la scheda mostra la sua giornata come prima di questa modifica

#### Scenario: Scelta di un'altra persona
- **WHEN** l'Amministratore sceglie Luca nel filtro
- **THEN** la scheda mostra gli interventi, le assenze, i lavori pianificati, il totale ore e gli avvisi di Luca per la giornata mostrata

#### Scenario: Cambio di giorno
- **WHEN** l'Amministratore, con il filtro su Luca, tocca "giorno precedente"
- **THEN** la scheda mostra il giorno precedente di Luca

#### Scenario: Persone proposte
- **WHEN** l'Amministratore apre il filtro
- **THEN** vede se stesso e i dipendenti attivi con RegistraOre della sola azienda corrente, non i disattivati né quelli che non registrano ore

#### Scenario: Operatore
- **WHEN** un Operatore apre la scheda Oggi, anche con `?dipendente=<id di un collega>` nell'URL
- **THEN** non vede il filtro "Persona" e la scheda mostra solo i propri dati

### Requirement: Rapportini di un'altra persona dalla scheda Oggi
Con un'altra persona nel filtro, l'Amministratore MUST poter aprire, modificare ed eliminare gli interventi e le
assenze di quella persona e registrarne i lavori pianificati, con le regole del mese, delle date future e delle
ore giornaliere applicate a quella persona. Proposte dei colleghi, coda del dispositivo e copia della giornata
MUST NOT comparire.

#### Scenario: Correzione di una durata
- **WHEN** l'Amministratore, con il filtro su Luca, apre un intervento di Luca e porta la Tosatura da 2 h a 2 h 30
- **THEN** il sistema salva l'intervento ancora a nome di Luca, ricalcola gli importi e aggiorna ModificatoDaId con l'Amministratore

#### Scenario: Registra un lavoro pianificato di un collega
- **WHEN** l'Amministratore, con il filtro su Marco, tocca "Registra" su un lavoro pianificato di Marco e salva
- **THEN** l'intervento appartiene a Marco ed è collegato al lavoro, che risulta Svolto

#### Scenario: Elementi solo personali
- **WHEN** l'Amministratore ha il filtro su Luca
- **THEN** la scheda non mostra le proposte dei colleghi né gli interventi in coda sul dispositivo, e il menu della giornata non offre "Copia un altro giorno…" né "Copia su oggi"

#### Scenario: Mese chiuso
- **WHEN** l'Amministratore, con il filtro su Luca, apre un giorno di un mese Chiuso
- **THEN** il "+" non è visibile, l'app mostra "Mese chiuso alle modifiche" e il server risponde 409 a ogni modifica

#### Scenario: Giornata troppo lunga per la persona
- **WHEN** l'Amministratore registra per Luca un intervento che porta il totale di Luca in quella data oltre 16 ore
- **THEN** il sistema risponde 400, contando solo le ore di Luca

#### Scenario: Senza rete
- **WHEN** l'Amministratore, senza connessione, salva un intervento per Luca
- **THEN** l'app non lo mette in coda e mostra che per registrare per un'altra persona serve la connessione

### Requirement: Giornata di un dipendente nell'area amministrativa
Il sistema SHALL offrire all'Amministratore, nell'area amministrativa, gli interventi di una giornata di un
dipendente con importi e avvisi, e i lavori pianificati di quel dipendente in un intervallo di date. Un
riferimento a un dipendente di un'altra azienda MUST dare 400.

#### Scenario: Interventi della giornata
- **WHEN** l'Amministratore chiama `GET /api/v1/aziende/{aziendaId}/admin/interventi/giornata?dipendenteId=<Luca>&data=2026-12-11`
- **THEN** riceve solo gli interventi di Luca di quella data, con importi e avvisi (oltre 10 ore, assenza nello stesso giorno)

#### Scenario: Chiamata di un Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/interventi/giornata` o `GET /api/v1/aziende/{aziendaId}/admin/agenda`
- **THEN** il sistema risponde 403

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `GET /api/v1/aziende/{aziendaId}/admin/interventi/giornata`
- **THEN** il sistema risponde 404

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A chiama `admin/interventi/giornata` o `admin/agenda` con `dipendenteId` di un dipendente dell'azienda B
- **THEN** il sistema risponde 400 sul campo `dipendenteId`, come se il dipendente non esistesse

#### Scenario: Agenda di un dipendente
- **WHEN** l'Amministratore chiama `GET /api/v1/aziende/{aziendaId}/admin/agenda?dipendenteId=<Marco>&dal=2026-12-12&al=2026-12-19`
- **THEN** riceve i lavori pianificati non annullati assegnati a Marco in quell'intervallo, nello stesso formato dell'agenda personale

#### Scenario: Importi non esposti all'Operatore
- **WHEN** Luca, Operatore, apre la propria scheda Oggi dopo che l'Amministratore ha corretto un suo intervento
- **THEN** le risposte che riceve non contengono tariffe, costi né importi
