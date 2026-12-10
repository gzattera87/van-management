# attrezzature Specification

## Purpose
Catalogo delle attrezzature e dei materiali con costo orario o unitario addebitato al cliente.

## Requirements

### Requirement: Catalogo di attrezzature e materiali
L'Amministratore MUST poter gestire attrezzature e materiali con nome, tipo di
costo (Orario o Unitario), costo, unità di misura e attivo. Il costo è quello
addebitato al cliente. L'unità di misura SHALL essere scelta tra le unità di
misura dell'azienda e non scritta liberamente.

#### Scenario: Attrezzatura a costo orario
- **WHEN** l'Amministratore crea "Decespugliatore", TipoCosto Orario, Costo 5,00
- **THEN** l'attrezzatura viene salvata con l'unità di misura "h", qualunque unità sia stata indicata

#### Scenario: Materiale a costo unitario
- **WHEN** l'Amministratore crea "Conferimento verde", TipoCosto Unitario, Costo 35,00, scegliendo l'unità "viaggio"
- **THEN** l'attrezzatura viene salvata con `unitaMisuraId` dell'unità "viaggio" e `unitaMisura` "viaggio"
- **AND** negli interventi si indica il numero di viaggi

#### Scenario: Unità obbligatoria per i costi unitari
- **WHEN** l'Amministratore salva un elemento Unitario senza unità di misura
- **THEN** il sistema risponde 400

#### Scenario: Costo zero ammesso
- **WHEN** l'Amministratore crea "Rastrello" con costo 0,00
- **THEN** il sistema lo salva: l'uso viene tracciato ma non addebitato

#### Scenario: Attrezzatura di un'altra azienda
- **WHEN** l'Amministratore modifica `attrezzature/{id}` con l'Id di un'attrezzatura di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Disattivazione di un elemento usato
- **WHEN** l'Amministratore elimina un'attrezzatura usata in un intervento
- **THEN** il sistema la disattiva invece di cancellarla

### Requirement: Attrezzature visibili agli operatori senza prezzi
Il sistema SHALL esporre agli Operatori le attrezzature attive con nome, tipo di
costo e unità di misura, senza il costo.

#### Scenario: Operatore che legge il catalogo
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** riceve le attrezzature attive con `id`, `nome`, `tipoCosto`, `unitaMisura` e senza `costo`

### Requirement: Unità di misura valida per l'attrezzatura
L'unità indicata per un'attrezzatura Unitaria MUST appartenere all'azienda, non essere l'unità
"h" ed essere attiva; un'attrezzatura che già usa un'unità poi disattivata MAY essere salvata
mantenendo quella unità.

#### Scenario: Unità di un'altra azienda
- **WHEN** l'Amministratore salva un'attrezzatura Unitaria con `unitaMisuraId` di un'unità di un'altra azienda
- **THEN** il sistema risponde 400 sul campo `unitaMisuraId`

#### Scenario: Unità inesistente o disattivata
- **WHEN** l'Amministratore crea un'attrezzatura Unitaria con un'unità inesistente o disattivata
- **THEN** il sistema risponde 400 sul campo `unitaMisuraId`

#### Scenario: Ore per un costo unitario
- **WHEN** l'Amministratore salva un'attrezzatura Unitaria con l'unità "h"
- **THEN** il sistema risponde 400 con il motivo "Per un costo a ore scegli il tipo Orario"

#### Scenario: Unità disattivata già in uso
- **WHEN** l'unità "sacco" è stata disattivata e l'Amministratore cambia il costo di "Terriccio" lasciando "sacco"
- **THEN** il sistema salva la modifica e "Terriccio" resta in "sacco"

#### Scenario: Modulo dell'attrezzatura
- **WHEN** l'Amministratore apre il modulo di un'attrezzatura e sceglie "A unità"
- **THEN** l'unità si sceglie da un elenco con le unità attive dell'azienda, escluse le ore, nell'ordine dell'anagrafica

### Requirement: Sigla dell'unità nelle letture
Le letture che mostrano attrezzature e loro utilizzi (catalogo dell'Amministratore, cataloghi
per l'inserimento, interventi, report per cliente PDF ed Excel) SHALL riportare in `unitaMisura`
la sigla attuale dell'unità di misura.

#### Scenario: Sigla rinominata
- **WHEN** l'Amministratore rinomina l'unità "pz" in "pezzi"
- **THEN** il catalogo, gli interventi e i report mostrano "pezzi" per le attrezzature che la usano, senza variazione di quantità e importi

#### Scenario: Operatore che legge il catalogo
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** riceve le attrezzature attive con `id`, `nome`, `tipoCosto`, `unitaMisura` (sigla) e senza `costo`
