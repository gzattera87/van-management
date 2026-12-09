# canoni Specification

## Purpose
Contratti di canone mensile dei clienti (importo, periodo, attività comprese) e loro applicazione nel report del mese, con voci extra a consuntivo e confronto riservato all'amministratore.

## Requirements

### Requirement: Contratto di canone
L'Amministratore MUST poter definire per un cliente contratti di canone con importo
mensile, data di inizio, data di fine facoltativa, elenco delle attività comprese e
i flag ComprendeTrasferte e ComprendeAttrezzature. Per un cliente MUST NOT esistere
due contratti con periodi sovrapposti.

#### Scenario: Canone condominio
- **WHEN** l'Amministratore crea per "Condominio Le Rose" un canone di 350,00 €/mese da gennaio, con Tosatura prato, Pulizia aiuole, Raccolta foglie comprese e trasferte comprese
- **THEN** il contratto viene salvato

#### Scenario: Sovrapposizione
- **WHEN** l'Amministratore crea un secondo contratto che si sovrappone al primo
- **THEN** il sistema risponde 409

#### Scenario: Attività di un'altra azienda
- **WHEN** il contratto indica tra le attività comprese l'Id di un'attività di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/clienti/{id}/canoni`
- **THEN** il sistema risponde 403

### Requirement: Applicazione del canone nel mese
Per un cliente con contratto attivo in un mese, il riepilogo e il report SHALL
riportare il canone come voce fissa e SHALL addebitare a consuntivo solo le righe di
attività non comprese, le attrezzature se non comprese e le trasferte se non
comprese. Il canone SHALL essere addebitato anche senza interventi nel mese.

#### Scenario: Mese con un lavoro extra
- **WHEN** a novembre il condominio ha 12 h di Tosatura (compresa) e 4 h di Potatura alberi (non compresa, 32,00 €/h) e trasferte comprese
- **THEN** l'imponibile è 350,00 + 128,00 = 478,00

#### Scenario: Mese senza interventi
- **WHEN** a gennaio il condominio non ha interventi
- **THEN** il riepilogo di gennaio include il condominio con imponibile 350,00

#### Scenario: Contratto iniziato a metà mese
- **WHEN** il contratto inizia il 16 del mese
- **THEN** il canone del primo mese è comunque intero (nessun rateo), salvo modifica manuale dell'importo nel report prima della chiusura

### Requirement: Confronto canone e consuntivo
Per i clienti a canone il riepilogo amministrativo SHALL mostrare anche il valore a
consuntivo di quanto compreso nel canone; questo valore MUST NOT comparire nei PDF.

#### Scenario: Canone sottostimato
- **WHEN** il valore a consuntivo compreso è 512,00 e il canone 350,00
- **THEN** il riepilogo mostra il cliente con l'indicatore "Consuntivo oltre il canone (+162,00)"
