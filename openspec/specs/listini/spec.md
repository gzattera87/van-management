# listini Specification

## Purpose

Listini di vendita con prezzi per articolo, da associare ai clienti e da scegliere sui documenti di vendita.

## Requirements

### Requirement: Anagrafica dei listini
Amministratore e Ufficio MUST poter creare, modificare e disattivare listini con un nome unico per azienda e una descrizione facoltativa.

#### Scenario: Nuovo listino
- **WHEN** l'Ufficio crea il listino "Rivenditori"
- **THEN** il listino è attivo e senza prezzi

#### Scenario: Nome duplicato
- **WHEN** si crea un listino con il nome di un altro, anche disattivato
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si apre o si modifica il listino di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/listini`
- **THEN** il sistema risponde 403 e non riceve prezzi

### Requirement: Prezzi del listino
Amministratore e Ufficio MUST poter impostare e togliere in un listino il prezzo di un singolo articolo, vedendo accanto il prezzo base.

#### Scenario: Prezzo impostato
- **GIVEN** "BAT-LI-100" con prezzo base 890,00 €
- **WHEN** l'Ufficio imposta 820,00 € nel listino "Rivenditori"
- **THEN** il listino mostra 820,00 € e il prezzo base resta 890,00 €

#### Scenario: Prezzo tolto
- **WHEN** si toglie il prezzo dell'articolo dal listino
- **THEN** per quel listino torna a valere il prezzo base

#### Scenario: Prezzo negativo
- **WHEN** si imposta un prezzo negativo
- **THEN** il sistema risponde 400

#### Scenario: Articolo di un'altra azienda
- **WHEN** si imposta il prezzo di un articolo di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore imposta un prezzo
- **THEN** il sistema risponde 403

### Requirement: Prezzo di un articolo per listino
Il prezzo proposto per un articolo SHALL essere quello del listino scelto; in mancanza di quel prezzo, o senza listino, SHALL essere il prezzo base. Il listino MUST NOT cambiare il costo né la tariffa della manodopera.

#### Scenario: Articolo nel listino
- **WHEN** si aggiunge "BAT-LI-100" a un documento con listino "Rivenditori"
- **THEN** la riga riceve 820,00 €

#### Scenario: Articolo non nel listino
- **WHEN** si aggiunge un articolo senza prezzo in "Rivenditori"
- **THEN** la riga riceve il prezzo base

#### Scenario: Manodopera
- **WHEN** si aggiunge una riga di manodopera a un documento con un listino
- **THEN** la riga riceve la tariffa del tipo di lavorazione

#### Scenario: Prezzo di listino cambiato dopo
- **WHEN** si cambia un prezzo nel listino
- **THEN** i documenti già salvati mantengono i loro prezzi

### Requirement: Eliminazione dei listini
Un listino usato da un cliente o da un documento SHALL essere disattivato, uno mai usato SHALL essere cancellato con i suoi prezzi. Un listino disattivato MUST NOT essere scelto nei nuovi documenti.

#### Scenario: Listino usato
- **WHEN** si elimina un listino presente in un preventivo
- **THEN** il listino è disattivato e il preventivo non cambia

#### Scenario: Listino mai usato
- **WHEN** si elimina un listino mai usato
- **THEN** il sistema risponde 204 e il listino non esiste più

#### Scenario: Scelta di un listino disattivato
- **WHEN** si salva un documento scegliendo un listino disattivato che non aveva già
- **THEN** il sistema risponde 400
