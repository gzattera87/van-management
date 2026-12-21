# unita-misura Specification

## Purpose
Unità di misura dell'azienda, con i decimali ammessi, usate da articoli e documenti.

## Requirements

### Requirement: Anagrafica delle unità di misura
Amministratore e Ufficio MUST poter gestire le unità di misura con sigla (al massimo 15
caratteri, unica tra le attive senza distinzione di maiuscole e spazi ai bordi), descrizione,
ordine e numero di decimali ammessi nelle quantità (da 0 a 3).

#### Scenario: Nuova unità
- **WHEN** l'Ufficio crea l'unità "m²" con 2 decimali
- **THEN** il sistema risponde 201 e l'unità compare in fondo all'elenco, attiva

#### Scenario: Sigla duplicata
- **WHEN** si crea "PZ " e l'azienda ha già l'unità attiva "pz"
- **THEN** il sistema risponde 409

#### Scenario: Unità di un'altra azienda
- **WHEN** si modifica l'unità di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/gestione/unita-misura`
- **THEN** il sistema risponde 403

### Requirement: Eliminazione delle unità in uso
L'eliminazione di un'unità usata SHALL disattivarla; un'unità mai usata SHALL essere cancellata.

#### Scenario: Unità usata
- **WHEN** si elimina un'unità usata da un'altra voce di anagrafica
- **THEN** il sistema risponde con `disattivato: true` e l'unità non è più tra le scelte

#### Scenario: Unità mai usata
- **WHEN** si elimina un'unità mai usata
- **THEN** il sistema risponde 204 e l'unità non esiste più

### Requirement: Unità iniziali e unità delle ore
Ogni nuova azienda SHALL avere le unità h, pz, m, m², m³, kg, l, conf, rotolo. L'unità "h" è di
sistema e MUST NOT essere modificata, disattivata o eliminata.

#### Scenario: Azienda appena creata
- **WHEN** l'Amministratore apre le unità di un'azienda appena creata
- **THEN** trova le unità iniziali in quell'ordine

#### Scenario: Modifica dell'unità delle ore
- **WHEN** si modifica, disattiva o elimina l'unità "h"
- **THEN** il sistema risponde 400 con "L'unità delle ore non è modificabile"

### Requirement: Ritorno alla Configurazione
La pagina con l'elenco delle unità di misura SHALL mostrare il tasto «Indietro» che riporta
alla Configurazione, come le altre anagrafiche di configurazione.

#### Scenario: Tasto Indietro
- **WHEN** l'Ufficio apre le unità di misura dalla Configurazione e preme «Indietro»
- **THEN** torna alla pagina Configurazione

#### Scenario: Apertura diretta
- **WHEN** l'Ufficio apre l'indirizzo delle unità di misura senza passare dalla Configurazione e preme «Indietro»
- **THEN** va comunque alla pagina Configurazione
