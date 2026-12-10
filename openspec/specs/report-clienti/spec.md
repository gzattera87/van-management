# report-clienti Specification

## Purpose
Report mensile per cliente (JSON, PDF ed Excel) con attività, persone e importi pronti per la fattura, incluso il caso dei clienti a canone mensile.

## Requirements

### Requirement: Report dei clienti a canone
Il report di un cliente a canone SHALL mostrare la voce "Canone mensile" con il
periodo, l'elenco degli interventi compresi con le sole durate (senza importi) e,
separatamente, le voci extra canone con i rispettivi importi.

#### Scenario: PDF per il condominio
- **WHEN** l'Amministratore genera il PDF dettagliato del condominio a canone
- **THEN** il PDF mostra il canone, gli interventi compresi con data, persone, attività e ore, e la sezione "Extra canone" con importi e totale

### Requirement: Riepilogo del mese per cliente
L'Amministratore MUST poter vedere per ogni mese l'elenco dei clienti con
interventi, con ore totali, manodopera, attrezzature, trasferte, imponibile e
stato di fatturazione, ordinato per imponibile decrescente, e il totale del mese.
Per i mesi non chiusi i valori SHALL essere calcolati dagli interventi; per i mesi
chiusi SHALL essere quelli salvati alla chiusura.

#### Scenario: Mese in verifica
- **WHEN** l'Amministratore apre il riepilogo di novembre InVerifica
- **THEN** vede i clienti con i totali aggiornati all'ultima modifica degli interventi

#### Scenario: Solo i clienti dell'azienda
- **WHEN** l'Amministratore dell'azienda A apre il riepilogo di novembre
- **THEN** vede solo clienti e interventi dell'azienda A

#### Scenario: Report di un cliente di un'altra azienda
- **WHEN** l'Amministratore chiede `periodi/2026/11/clienti/{id}` o il relativo PDF con l'Id di un cliente di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore sul riepilogo
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/periodi/2026/11/clienti`
- **THEN** il sistema risponde 403

### Requirement: Report dettagliato per cliente
Il report di un cliente per un mese SHALL contenere: dati dell'azienda corrente (ragione sociale, P.IVA, sede) e del
cliente, periodo, per ogni indirizzo gli interventi in ordine di data con
dipendente, attività, durata, tariffa e importo, attrezzature con quantità, costo
e importo, trasferta con km e importo; un riepilogo delle ore per attività e per
dipendente; i subtotali di manodopera, attrezzature e trasferte; imponibile, IVA e totale.

#### Scenario: Cliente con due indirizzi
- **WHEN** l'Amministratore apre il report di "Giulia Verdi" per novembre
- **THEN** vede due sezioni, "Villa" e "Casa al mare", ciascuna con i propri interventi e subtotale
- **AND** in fondo il riepilogo per attività, per dipendente e i totali

#### Scenario: Coerenza dei totali
- **WHEN** si sommano gli importi delle righe del report
- **THEN** la somma coincide con l'imponibile del cliente nel riepilogo del mese

#### Scenario: IVA
- **WHEN** l'imponibile è 1.234,56 e l'aliquota 22
- **THEN** il report mostra IVA 271,60 e totale 1.506,16

### Requirement: PDF del report
Il sistema SHALL generare il report di un cliente in PDF nei formati "dettagliato"
(come il report, senza tariffe orarie delle singole persone se l'opzione
"Nascondi tariffe" è attiva) e "sintetico" (ore e importi raggruppati per attività,
attrezzature e trasferte, senza nomi dei dipendenti).

#### Scenario: Scaricamento del PDF
- **WHEN** l'Amministratore sceglie "PDF dettagliato" per Giulia Verdi novembre
- **THEN** il sistema restituisce un PDF A4 di nome `green-sheets_2026-11_Giulia-Verdi.pdf`

#### Scenario: Condivisione da telefono
- **WHEN** l'Amministratore sceglie "Condividi" sul telefono
- **THEN** l'app apre la condivisione di sistema con il PDF allegato (WhatsApp, email…)

#### Scenario: Mese provvisorio
- **WHEN** il PDF viene generato per un mese non chiuso
- **THEN** ogni pagina riporta la dicitura "PROVVISORIO"

### Requirement: Export Excel del mese
Il sistema SHALL generare un file Excel del mese con un foglio "Riepilogo" (una
riga per cliente con dati fiscali e totali) e un foglio "Dettaglio" (una riga per
riga di attività, utilizzo di attrezzatura e trasferta, con data, cliente,
indirizzo, dipendente, voce, quantità, unità, prezzo, importo).

#### Scenario: Export di novembre
- **WHEN** l'Amministratore sceglie "Esporta Excel" per novembre
- **THEN** riceve `green-sheets_2026-11.xlsx` con i due fogli e i totali coincidenti con il riepilogo
