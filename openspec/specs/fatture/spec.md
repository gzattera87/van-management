# fatture Specification

## Purpose

Fatture di acconto, saldo e libere, note di credito, numerazione ed esportazione per il commercialista.

## Requirements

### Requirement: Fattura di acconto
Amministratore e Ufficio MUST poter creare da una commessa una fattura di acconto, da una rata prevista o da un
importo libero, ripartita tra le aliquote in proporzione agli imponibili.

#### Scenario: Acconto con due aliquote
- **GIVEN** una commessa con imponibili 950,00 € al 22% e 190,00 € al 10%
- **WHEN** si crea un acconto di 342,00 €
- **THEN** le righe sono 285,00 € e 57,00 €, l'IVA 62,70 € e 5,70 €, il totale 410,40 €

#### Scenario: Acconto oltre il residuo
- **WHEN** l'acconto supera quanto resta da fatturare
- **THEN** il sistema risponde 409 indicando il residuo

#### Scenario: Commessa di un'altra azienda
- **WHEN** si crea una fattura da una commessa di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Fattura a saldo
La fattura a saldo SHALL riportare i lavori del preventivo e delle varianti accettate e scomputare gli acconti
emessi, citandoli.

#### Scenario: Saldo dopo un acconto
- **GIVEN** la stessa commessa con l'acconto da 342,00 € già emesso
- **WHEN** si crea il saldo
- **THEN** gli imponibili sono 665,00 € e 133,00 €, il totale 957,60 €, con una riga negativa che cita l'acconto

#### Scenario: Acconto annullato da una nota di credito
- **WHEN** l'acconto è stato stornato del tutto
- **THEN** il saldo non lo scomputa

#### Scenario: Commessa già saldata
- **WHEN** si crea un secondo saldo
- **THEN** il sistema risponde 409

### Requirement: Fattura libera
Amministratore e Ufficio MUST poter creare una fattura senza commessa, con righe da articoli, lavorazioni o libere.

#### Scenario: Vendita al banco
- **WHEN** l'Ufficio fattura due accessori a un cliente senza commessa
- **THEN** la bozza calcola imponibile e IVA come un preventivo

### Requirement: Numerazione all'emissione
Il numero SHALL essere assegnato solo all'emissione, progressivo per anno e senza salti, in un'unica serie con le note
di credito. Una bozza MUST NOT avere numero.

#### Scenario: Continuazione della numerazione di Odoo
- **GIVEN** l'ultimo numero del 2027 impostato a 14
- **WHEN** si emette la prima fattura dall'app
- **THEN** il numero è 15

#### Scenario: Due emissioni insieme
- **WHEN** due persone emettono nello stesso momento
- **THEN** ricevono numeri diversi e consecutivi

#### Scenario: Emissione fallita
- **WHEN** l'XML non è valido o l'archivio non risponde
- **THEN** la fattura resta in bozza e nessun numero è consumato

#### Scenario: Data precedente all'ultima emessa
- **WHEN** si emette una fattura con data anteriore all'ultima emessa nell'anno
- **THEN** il sistema risponde 409 indicando la prima data ammessa

#### Scenario: Ultimo numero cambiato dopo
- **WHEN** si modifica l'ultimo numero dell'anno dopo la prima emissione
- **THEN** il sistema risponde 409

### Requirement: Documento emesso immutabile
Una fattura emessa MUST NOT essere modificata né eliminata, salvo la correzione di una scartata.

#### Scenario: Modifica di una fattura emessa
- **WHEN** si salva una modifica su una fattura emessa o caricata
- **THEN** il sistema risponde 409

#### Scenario: Anagrafica cambiata dopo
- **WHEN** dopo l'emissione cambia l'indirizzo del cliente
- **THEN** la fattura mantiene quello precedente

### Requirement: Note di credito
Amministratore e Ufficio MUST poter emettere note di credito totali o parziali su una fattura emessa, con importi
positivi e senza superare quanto resta da stornare per aliquota.

#### Scenario: Storno totale
- **WHEN** si crea una nota di credito totale
- **THEN** riporta gli stessi importi della fattura e la cita con numero e data

#### Scenario: Storno oltre il residuo
- **WHEN** la somma delle note di credito supererebbe la fattura
- **THEN** il sistema risponde 409

### Requirement: Scadenze d'incasso
L'emissione SHALL creare le scadenze d'incasso, la cui somma MUST essere uguale al totale.

#### Scenario: Una scadenza predefinita
- **WHEN** si emette una fattura con 30 giorni di pagamento
- **THEN** nasce una scadenza per l'intero importo, 30 giorni dopo la data

#### Scenario: Scadenze che non quadrano
- **WHEN** le scadenze indicate non sommano al totale
- **THEN** il sistema risponde 400

### Requirement: Esportazione per il commercialista
Il sistema SHALL esportare per un mese un archivio con gli XML, i PDF e un registro Excel delle fatture.

#### Scenario: Esportazione di marzo
- **WHEN** l'Ufficio esporta marzo 2027
- **THEN** riceve un file con tutti i documenti emessi a marzo e un registro con imponibile e IVA per aliquota

### Requirement: Accesso alle fatture
Le fatture SHALL essere accessibili solo ad Amministratore e Ufficio dell'azienda.

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/fatture`
- **THEN** il sistema risponde 403 e non riceve importi

#### Scenario: Fattura di un'altra azienda
- **WHEN** si apre la fattura di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Righe da articolo in fattura
Nelle fatture con righe modificabili l'app MUST permettere di aggiungere una riga scegliendo un articolo, che riceve descrizione, unità, aliquota e prezzo secondo il listino della fattura.

#### Scenario: Vendita al banco da listino
- **WHEN** in una fattura libera con "Rivenditori" si sceglie "BAT-LI-100"
- **THEN** la riga ha 820,00 €, modificabile

#### Scenario: Articolo di un'altra azienda
- **WHEN** si salva una riga con un articolo di un'altra azienda
- **THEN** il sistema risponde 400

### Requirement: Listino della fattura
Nelle fatture libere e a consuntivo in bozza Amministratore e Ufficio MUST poter scegliere il listino, proposto rispettivamente dal cliente e dalla commessa. Al cambio l'app MUST chiedere se ricalcolare le righe da articolo, mantenendo quantità e sconti.

#### Scenario: Proposta dal cliente
- **WHEN** si crea una fattura libera per un cliente con "Rivenditori"
- **THEN** la fattura ha "Rivenditori"

#### Scenario: Ricalcolo confermato
- **WHEN** si cambia listino e si conferma il ricalcolo
- **THEN** le righe da articolo hanno i prezzi del nuovo listino e le righe scritte a mano non cambiano

#### Scenario: Fattura emessa
- **WHEN** si cambia il listino di una fattura emessa
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si salva una fattura con il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva una fattura
- **THEN** il sistema risponde 403 e non riceve importi

### Requirement: Listino nelle fatture derivate
Acconto, saldo e nota di credito SHALL riportare il listino della commessa o della fattura d'origine e i prezzi già concordati; il listino MUST NOT essere modificabile.

#### Scenario: Saldo
- **GIVEN** una commessa con "Rivenditori" il cui listino ha cambiato prezzi dopo l'accettazione
- **WHEN** si crea il saldo
- **THEN** le righe hanno i prezzi del preventivo accettato

#### Scenario: Tentativo di cambio
- **WHEN** si salva un listino diverso su un acconto, un saldo o una nota di credito
- **THEN** il sistema risponde 400
