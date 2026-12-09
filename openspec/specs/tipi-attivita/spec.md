# tipi-attivita Specification

## Purpose
Catalogo dei tipi di attività con ordine di visualizzazione e tariffa oraria facoltativa.

## Requirements

### Requirement: Catalogo dei tipi di attività
L'Amministratore MUST poter gestire i tipi di attività con nome (unico tra gli
attivi), ordine di visualizzazione, attivo e tariffa oraria facoltativa.

#### Scenario: Nuova attività senza tariffa propria
- **WHEN** l'Amministratore crea "Tosatura prato" senza tariffa
- **THEN** l'attività è disponibile e le sue ore si valorizzano con la tariffa del dipendente

#### Scenario: Attività con tariffa propria
- **WHEN** l'Amministratore crea "Progettazione" con TariffaOraria 60,00
- **THEN** le ore di Progettazione si valorizzano a 60,00 €/h qualunque dipendente le svolga

#### Scenario: Disattivazione di un'attività usata
- **WHEN** l'Amministratore elimina un'attività già usata in un intervento
- **THEN** il sistema la disattiva invece di cancellarla
- **AND** l'attività non compare più tra le scelte ma resta negli interventi esistenti

#### Scenario: Stesso nome in aziende diverse
- **WHEN** l'azienda B crea "Tosatura prato" già presente nell'azienda A
- **THEN** il sistema la salva: l'unicità del nome vale dentro l'azienda

#### Scenario: Attività di un'altra azienda
- **WHEN** l'Amministratore modifica `tipi-attivita/{id}` con l'Id di un'attività di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Eliminazione di un'attività mai usata
- **WHEN** l'Amministratore elimina un'attività mai usata
- **THEN** il sistema la cancella

### Requirement: Attività iniziali
Il sistema SHALL creare per ogni nuova azienda (bootstrap o creazione da piattaforma) un elenco di attività di esempio:
Tosatura prato, Potatura siepi, Potatura alberi, Pulizia aiuole, Raccolta foglie,
Irrigazione, Semina e trapianti, Trattamenti, Sopralluogo, Progettazione.

#### Scenario: Primo avvio
- **WHEN** l'Amministratore apre "Anagrafiche › Attività" di un'azienda appena creata
- **THEN** trova le attività di esempio, tutte senza tariffa propria

### Requirement: Catalogo visibile agli operatori senza prezzi
Il sistema SHALL esporre agli Operatori le attività attive in ordine, senza tariffa.

#### Scenario: Operatore che legge il catalogo
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** riceve le attività attive con `id`, `nome` e senza il campo `tariffaOraria`
