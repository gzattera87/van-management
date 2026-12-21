## Why

Le fatture dell'app sono implementate e validate sullo schema (change `add-fatturazione`), ma restano
passaggi che dipendono da persone e servizi esterni: il portale Fatture e Corrispettivi, il
commercialista, l'Agenzia delle Entrate e Odoo. Vanno chiusi prima di spegnere Odoo e non sono codice.

## What Changes

- Controllo di tre XML di prova con lo strumento di verifica del portale.
- Approvazione del commercialista su nature, bollo, scomputo degli acconti e termini.
- Dati di partenza da Mattia: ultimo numero usato, formato della numerazione, due XML emessi con Odoo.
- Adesione di Mattia al servizio di conservazione dell'Agenzia delle Entrate.
- Esportazione da Odoo di fatture in XML e PDF prima della disdetta.

## Capabilities

### New Capabilities

- `verifica-fatturazione`: condizioni esterne da soddisfare prima di emettere le prime fatture reali dall'app.

### Modified Capabilities

Nessuna.

## Impact

Nessun codice. Può portare a correzioni di `add-fatturazione` (nature, bollo, numerazione) se gli esiti lo richiedono.
