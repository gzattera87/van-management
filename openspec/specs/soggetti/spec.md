# soggetti Specification

## Purpose

Anagrafica unica di clienti, potenziali e fornitori, con dati fiscali, recapiti e importazione.

## Requirements

### Requirement: Anagrafica unica dei soggetti
Amministratore e Ufficio MUST poter gestire soggetti privati, aziende ed enti, ciascuno
potenziale o cliente, fornitore, o entrambe le cose, con dati fiscali, recapiti e indirizzo.

#### Scenario: Cliente e fornitore
- **WHEN** "Elettronica Nord srl", già fornitore, diventa anche cliente
- **THEN** resta un solo soggetto, presente nei due elenchi

#### Scenario: Soggetto senza ruolo
- **WHEN** si salva un soggetto che non è né potenziale, né cliente, né fornitore
- **THEN** il sistema risponde 400

#### Scenario: Partita IVA errata
- **WHEN** si salva una partita IVA italiana con carattere di controllo errato
- **THEN** il sistema risponde 400 sul campo `partitaIva`

#### Scenario: Partita IVA già presente
- **WHEN** si crea un soggetto con la partita IVA di un altro
- **THEN** il sistema risponde 409 indicando il soggetto esistente

#### Scenario: Soggetto simile
- **WHEN** si crea un soggetto con lo stesso telefono di uno esistente
- **THEN** l'app lo segnala e permette di aprire l'esistente o di proseguire

#### Scenario: Soggetto di un'altra azienda
- **WHEN** si apre il soggetto di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/soggetti`
- **THEN** il sistema risponde 403

### Requirement: Da potenziale a cliente
Un potenziale SHALL essere salvabile con un nome e un solo recapito e SHALL diventare cliente
mantenendo contatti, diario e documenti.

#### Scenario: Primo contatto telefonico
- **WHEN** l'Ufficio salva "Marco Riva" con il solo telefono come potenziale
- **THEN** il soggetto è salvato

#### Scenario: Conferma
- **WHEN** "Marco Riva" diventa cliente
- **THEN** passa nell'elenco dei clienti con il suo diario e senza reinserire dati

#### Scenario: Potenziale senza recapiti
- **WHEN** si salva un potenziale senza telefono, email né PEC
- **THEN** il sistema risponde 400

### Requirement: Eliminazione dei soggetti
Un soggetto senza documenti né veicoli collegati SHALL essere cancellato con contatti e diario;
altrimenti SHALL essere disattivato.

#### Scenario: Potenziale mai concretizzato
- **WHEN** si elimina un potenziale senza documenti
- **THEN** i suoi dati personali non sono più nel database

### Requirement: Importazione dei soggetti
Il sistema SHALL permettere di importare clienti e fornitori da Excel, riconoscendo i già
presenti da partita IVA, codice fiscale o denominazione.

#### Scenario: Fornitore già cliente
- **WHEN** il file dei fornitori contiene la partita IVA di un cliente esistente
- **THEN** l'anteprima propone di aggiungere il ruolo Fornitore a quel soggetto

### Requirement: Listino predefinito del cliente
Amministratore e Ufficio MUST poter indicare su un cliente o potenziale un listino predefinito, facoltativo, proposto nei suoi nuovi documenti.

#### Scenario: Associazione
- **WHEN** l'Ufficio assegna il listino "Rivenditori" a "Camper Sud srl"
- **THEN** i nuovi documenti di quel cliente propongono "Rivenditori"

#### Scenario: Predefinito disattivato
- **WHEN** il listino predefinito del cliente è disattivato
- **THEN** i nuovi documenti propongono il prezzo base

#### Scenario: Cambio del predefinito
- **WHEN** si cambia il listino predefinito di un cliente
- **THEN** i suoi documenti esistenti non cambiano

#### Scenario: Listino di un'altra azienda
- **WHEN** si salva un soggetto con il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva un soggetto
- **THEN** il sistema risponde 403

### Requirement: Fornitore di un collaboratore
Un soggetto collegato a un collaboratore MUST restare fornitore e MUST NOT essere cancellato.

#### Scenario: Eliminazione
- **WHEN** si elimina un fornitore collegato a un collaboratore
- **THEN** il soggetto è disattivato e il collegamento resta

#### Scenario: Ruolo di fornitore tolto
- **WHEN** si toglie il ruolo di fornitore a un soggetto collegato a un collaboratore
- **THEN** il sistema risponde 409 con il nome del collaboratore
