# unita-misura Specification

## Purpose

Elenco delle unità di misura dell'azienda (pz, sacco, viaggio, m³...) da cui si scelgono le unità
di attrezzature e materiali, così che le quantità siano espresse in modo coerente in interventi e report.

## Requirements

### Requirement: Anagrafica delle unità di misura
L'Amministratore MUST poter gestire le unità di misura dell'azienda con sigla (obbligatoria, al
massimo 15 caratteri, unica tra le attive senza distinzione di maiuscole e spazi ai bordi),
descrizione facoltativa (al massimo 60 caratteri), ordine di visualizzazione e attivo.

#### Scenario: Nuova unità
- **WHEN** l'Amministratore crea l'unità con sigla "m³" e descrizione "metro cubo"
- **THEN** il sistema risponde 201 e l'unità compare in fondo all'elenco, attiva

#### Scenario: Sigla duplicata
- **WHEN** l'Amministratore crea "PZ " e l'azienda ha già l'unità attiva "pz"
- **THEN** il sistema risponde 409 con il motivo "Esiste già un elemento attivo con questo nome"

#### Scenario: Sigla mancante o troppo lunga
- **WHEN** l'Amministratore salva un'unità con sigla vuota o di 16 caratteri
- **THEN** il sistema risponde 400

#### Scenario: Riordino
- **WHEN** l'Amministratore invia il nuovo ordine degli Id delle unità
- **THEN** l'elenco delle unità e le scelte del modulo attrezzatura seguono quell'ordine

#### Scenario: Stessa sigla in aziende diverse
- **WHEN** l'azienda B crea "sacco" già presente nell'azienda A
- **THEN** il sistema la salva: l'unicità della sigla vale dentro l'azienda

#### Scenario: Unità di un'altra azienda
- **WHEN** l'Amministratore modifica o elimina `unita-misura/{id}` con l'Id di un'unità di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Utente che non è dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `GET /api/v1/aziende/{aziendaId}/admin/unita-misura`
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET` o `POST /api/v1/aziende/{aziendaId}/admin/unita-misura`
- **THEN** il sistema risponde 403

### Requirement: Eliminazione delle unità in uso
L'eliminazione di un'unità usata da almeno un'attrezzatura (attiva o no) SHALL disattivarla
invece di cancellarla; un'unità mai usata SHALL essere cancellata.

#### Scenario: Unità usata
- **WHEN** l'Amministratore elimina "sacco", usata dall'attrezzatura "Terriccio"
- **THEN** il sistema risponde 200 con `disattivato: true`
- **AND** "Terriccio" continua a mostrare "sacco" ma "sacco" non è più tra le scelte per altre attrezzature

#### Scenario: Unità mai usata
- **WHEN** l'Amministratore elimina un'unità non usata da nessuna attrezzatura
- **THEN** il sistema risponde 204 e l'unità non esiste più

### Requirement: Unità di sistema "h"
Ogni azienda SHALL avere l'unità "h" (ore), usata dalle attrezzature a costo orario. L'unità "h"
MUST NOT essere modificata, disattivata o eliminata.

#### Scenario: Modifica dell'unità delle ore
- **WHEN** l'Amministratore modifica la sigla dell'unità "h" o la disattiva
- **THEN** il sistema risponde 400 con il motivo "L'unità delle ore non è modificabile"

#### Scenario: Eliminazione dell'unità delle ore
- **WHEN** l'Amministratore elimina l'unità "h"
- **THEN** il sistema risponde 400 e l'unità resta attiva

#### Scenario: Elenco delle unità
- **WHEN** l'Amministratore legge l'elenco delle unità
- **THEN** l'unità "h" è indicata come di sistema e l'app non permette di modificarla

### Requirement: Unità iniziali
Il sistema SHALL creare per ogni nuova azienda (bootstrap o creazione da piattaforma) le unità
h (di sistema), pz, sacco, viaggio, m³, kg, l, m.

#### Scenario: Primo avvio
- **WHEN** l'Amministratore apre "Anagrafiche › Unità" di un'azienda appena creata
- **THEN** trova le unità iniziali in quell'ordine, con "h" di sistema

### Requirement: Unità delle attrezzature esistenti
All'aggiornamento, per ogni azienda il sistema SHALL creare l'unità "h" e un'unità per ogni
unità di misura già scritta nelle sue attrezzature, unificando le scritture che differiscono
solo per maiuscole e spazi ai bordi, e collegare ogni attrezzatura alla sua unità. Le unità
iniziali non ancora presenti SHALL essere aggiunte in coda.

#### Scenario: Varianti della stessa unità
- **WHEN** prima dell'aggiornamento un'azienda ha attrezzature con unità "sacco", "Sacco " e "viaggio"
- **THEN** dopo l'aggiornamento esistono le unità "sacco" e "viaggio" e le prime due attrezzature usano "sacco"
- **AND** esistono anche h, pz, m³, kg, l, m, senza duplicare "sacco" e "viaggio"

#### Scenario: Attrezzature a ore
- **WHEN** prima dell'aggiornamento un'azienda ha attrezzature Orarie con unità "h"
- **THEN** dopo l'aggiornamento usano l'unità di sistema "h"

#### Scenario: Interventi e mesi chiusi invariati
- **WHEN** dopo l'aggiornamento l'Amministratore apre il report di un mese chiuso
- **THEN** quantità, unità e importi sono gli stessi di prima dell'aggiornamento
