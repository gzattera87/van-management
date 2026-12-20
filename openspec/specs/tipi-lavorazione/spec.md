# tipi-lavorazione Specification

## Purpose
Lavorazioni di officina con tariffa di vendita e costo orario standard, usate in distinte e preventivi.

## Requirements

### Requirement: Tariffe e costi standard della manodopera
L'Amministratore MUST poter gestire i tipi di lavorazione con nome, tariffa oraria di vendita,
costo orario standard, ordine e stato attivo. L'Ufficio SHALL poterli leggere e usare.

#### Scenario: Nuova lavorazione
- **WHEN** l'Amministratore crea "Impianto elettrico" a 48,00 €/h con costo standard 26,00 €/h
- **THEN** la lavorazione è disponibile per distinte e preventivi

#### Scenario: Ufficio che modifica una tariffa
- **WHEN** un utente Ufficio chiama `PUT /api/v1/aziende/{aziendaId}/admin/tipi-lavorazione/{id}`
- **THEN** il sistema risponde 403

#### Scenario: Operatore
- **WHEN** un Operatore chiede l'elenco delle lavorazioni di gestione
- **THEN** il sistema risponde 403 e non riceve tariffe né costi

#### Scenario: Lavorazione di un'altra azienda
- **WHEN** l'Amministratore modifica una lavorazione di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Lavorazione in uso
- **WHEN** si elimina una lavorazione usata
- **THEN** il sistema la disattiva
