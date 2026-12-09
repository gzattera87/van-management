# attrezzature Specification

## Purpose
Catalogo delle attrezzature e dei materiali con costo orario o unitario addebitato al cliente.

## Requirements

### Requirement: Catalogo di attrezzature e materiali
L'Amministratore MUST poter gestire attrezzature e materiali con nome, tipo di
costo (Orario o Unitario), costo, unità di misura e attivo. Il costo è quello
addebitato al cliente.

#### Scenario: Attrezzatura a costo orario
- **WHEN** l'Amministratore crea "Decespugliatore", TipoCosto Orario, Costo 5,00
- **THEN** l'attrezzatura viene salvata con unità di misura "h"

#### Scenario: Materiale a costo unitario
- **WHEN** l'Amministratore crea "Conferimento verde", TipoCosto Unitario, Costo 35,00, unità "viaggio"
- **THEN** l'attrezzatura viene salvata e negli interventi si indica il numero di viaggi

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
