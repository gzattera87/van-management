# registrazione-ore Specification

## Purpose

Ore di lavoro dei dipendenti su commesse, fasi e attività interne.

## Requirements

### Requirement: Registrazione delle proprie ore
Un dipendente con RegistraOre MUST poter registrare data, commessa, fase facoltativa, lavorazione, durata e note.

#### Scenario: Ore su una fase
- **WHEN** Luca registra 3 ore sulla fase "Impianto elettrico" della commessa 7/2027
- **THEN** la registrazione è salvata a suo nome e la fase passa a InCorso se era DaFare

#### Scenario: Attività interna
- **WHEN** Luca registra 1 ora senza commessa con la nota "Pulizia officina"
- **THEN** la registrazione è salvata come attività interna

#### Scenario: Attività interna senza nota
- **WHEN** registra ore senza commessa e senza nota
- **THEN** il sistema risponde 400

#### Scenario: Data futura
- **WHEN** si registrano ore per domani
- **THEN** il sistema risponde 400 con "Non puoi registrare ore future"

#### Scenario: Durata non valida
- **WHEN** con un passo di 15 minuti si registrano 50 minuti
- **THEN** il sistema risponde 400

#### Scenario: Giornata troppo lunga
- **WHEN** il totale del giorno supera 16 ore
- **THEN** il sistema risponde 400, mentre oltre 10 ore salva e l'app avvisa

#### Scenario: Commessa o fase non valida
- **WHEN** si indica una commessa annullata, una fase di un'altra commessa o una commessa di un'altra azienda
- **THEN** il sistema risponde 409 nel primo caso e 400 negli altri

#### Scenario: Prima ora su una commessa
- **WHEN** si registrano ore su una commessa DaIniziare che ha un veicolo
- **THEN** la commessa passa a InLavorazione

### Requirement: Ore proprie e altrui
Un Operatore MUST poter leggere e modificare solo le proprie ore. L'Amministratore MUST poterlo fare per tutti.

#### Scenario: Ore di un collega
- **WHEN** un Operatore chiede o modifica una registrazione di un collega
- **THEN** il sistema risponde 404

#### Scenario: Tentativo a nome di un altro
- **WHEN** un Operatore invia `dipendenteId` di un collega
- **THEN** la registrazione è salvata a suo nome

#### Scenario: Ore dimenticate
- **WHEN** l'Amministratore registra ore per Marco
- **THEN** appartengono a Marco e l'autore è l'Amministratore

#### Scenario: Ore nella commessa
- **WHEN** l'Ufficio apre le ore di una commessa
- **THEN** vede nomi, fasi e durate, senza costi orari

### Requirement: Registrazione idempotente
Un invio ripetuto con la stessa chiave del dispositivo MUST NOT creare una seconda registrazione.

#### Scenario: Risposta persa
- **WHEN** l'app reinvia una registrazione già salvata
- **THEN** il sistema risponde 200 con quella esistente
