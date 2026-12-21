## Why

È la funzione che permette di spegnere Odoo. Mattia emette le fatture da sé e le carica sul portale
Fatture e Corrispettivi: l'app deve produrre un XML che il portale accetti, con la numerazione che
continua quella in uso, e tenere traccia di cosa è stato fatturato per ogni commessa.

## What Changes

- **Fatture** da commessa (acconto, saldo) o libere, con numero assegnato solo all'emissione.
- **Note di credito**, totali o parziali.
- **XML FatturaPA** controllato sullo schema ufficiale prima di rendere definitivo il documento.
- **Stato sul portale** aggiornato a mano: da caricare, caricata, scartata.
- **PDF di cortesia** con la dicitura che non ha valore fiscale.
- **Scadenze di incasso** create dalla fattura.
- **Esportazione mensile** per il commercialista: XML, PDF e registro Excel.
- **BREAKING** per i dati: le aliquote senza imposta accettano solo i codici natura ammessi.

## Capabilities

### New Capabilities

- `fatture`: composizione, emissione, acconti e saldo, note di credito, esportazione.
- `fattura-elettronica`: XML, controlli, stato sul portale.

### Modified Capabilities

- `aliquote-iva`: elenco chiuso dei codici natura.
- `impostazioni-azienda`: dati per la fattura elettronica e numerazione.

## Impact

- Migration `Fatture`: `Fatture`, `RigheFattura`, `Scadenze`; nuove colonne di `Aziende`.
- Dipende da `add-ordini-commesse`. Gli schemi XSD ufficiali entrano nel repository.
- **Prima del primo uso reale** il commercialista verifica tre XML di prova: acconto, saldo, nota di credito.
- Da fare fuori dall'app: adesione al servizio gratuito di conservazione dell'Agenzia delle Entrate.
