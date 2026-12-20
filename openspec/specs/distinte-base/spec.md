# distinte-base Specification

## Purpose

Composizione degli assiemi in materiali e fasi di lavoro, con versioni e calcolo di costo, prezzo, ore e peso.

## Requirements

### Requirement: Composizione della distinta
Amministratore e Ufficio MUST poter comporre la distinta di un articolo Assieme con materiali
(quantità e scarto) e fasi di lavoro (tipo di lavorazione e minuti).

#### Scenario: Nuova distinta
- **WHEN** l'Ufficio aggiunge all'assieme "Impianto elettrico base" una batteria, 10 m di cavo con scarto 10% e 180 minuti di impianto elettrico
- **THEN** la bozza è salvata con due righe e una fase

#### Scenario: Articolo non Assieme
- **WHEN** si crea una distinta per un articolo Materiale
- **THEN** il sistema risponde 400

#### Scenario: Componente di un'altra azienda
- **WHEN** si aggiunge un articolo di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Distinta di un'altra azienda
- **WHEN** si apre la distinta di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/distinte/{id}`
- **THEN** il sistema risponde 403 e non riceve costi né prezzi

### Requirement: Assenza di cicli
Una distinta MUST NOT contenere sé stessa, nemmeno tramite sottodistinte, né superare 5 livelli.

#### Scenario: Ciclo indiretto
- **GIVEN** "Cucina" contiene "Mobile base"
- **WHEN** si aggiunge "Cucina" alla distinta di "Mobile base"
- **THEN** il sistema risponde 400 e mostra il percorso del ciclo

### Requirement: Versioni della distinta
Solo una bozza SHALL essere modificabile. L'attivazione SHALL archiviare la versione attiva, che
resta consultabile. Per ogni articolo possono esistere al massimo una versione attiva e una bozza.

#### Scenario: Nuova versione
- **GIVEN** la versione 1 è attiva
- **WHEN** l'Ufficio ne crea una copia, la modifica e la attiva
- **THEN** la versione 2 è attiva e la 1 è archiviata

#### Scenario: Modifica di una versione attiva
- **WHEN** si salva una modifica su una versione attiva
- **THEN** il sistema risponde 409

### Requirement: Calcolo di costo, prezzo, ore e peso
Il sistema SHALL calcolare costo, prezzo suggerito, ore e peso dai valori correnti di articoli e
lavorazioni, comprese le sottodistinte, e SHALL indicare i componenti senza costo o senza peso.

#### Scenario: Calcolo completo
- **GIVEN** batteria a costo 610,00 e listino 890,00, cavo a 1,20 e 2,50 al metro, impianto elettrico a 26,00 e 48,00 €/h
- **WHEN** si calcola la distinta con 1 batteria, 10 m di cavo con scarto 10% e 180 minuti
- **THEN** il costo è 701,20 € e il prezzo suggerito 1.061,50 €

#### Scenario: Componente senza costo
- **WHEN** un componente non ha un costo
- **THEN** il costo è indicato come parziale, con l'elenco dei componenti da completare

#### Scenario: Listino diverso dal prezzo suggerito
- **WHEN** il listino dell'assieme è diverso dal prezzo suggerito
- **THEN** l'app mostra la differenza e propone di aggiornarlo, senza farlo da sola

### Requirement: Ricerca degli utilizzi
Il sistema SHALL mostrare in quali distinte attive o in bozza compare un articolo.

#### Scenario: Articolo fuori produzione
- **WHEN** l'Ufficio apre "Dove è usato" di una batteria
- **THEN** vede le distinte che la contengono, con la quantità
