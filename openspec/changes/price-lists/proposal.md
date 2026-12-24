## Why

Oggi ogni articolo ha un solo prezzo, uguale per tutti i clienti: i prezzi concordati con un cliente vanno riscritti a mano riga per riga in ogni documento. Servono listini da associare ai clienti e da scegliere sul documento.

## What Changes

- **Anagrafica listini**: ogni listino ha i propri prezzi articolo per articolo. Dove un articolo non ha un prezzo nel listino vale il **prezzo base** dell'anagrafica articolo.
- **Listino del cliente**: sul soggetto si indica il listino predefinito (facoltativo).
- **Scelta sul documento**: preventivo, commessa e fattura hanno un listino, proposto da quello del cliente e modificabile finché il documento lo consente.
- **Cambio di listino in bozza**: l'app chiede se ricalcolare i prezzi delle righe da articolo; rifiutando, il nuovo listino vale solo per le righe aggiunte dopo.
- **Flusso preventivo → commessa → fattura**: la commessa eredita il listino del preventivo; acconto, saldo e nota di credito riportano i prezzi già concordati e non permettono di cambiarlo.
- **Fattura a consuntivo**: i materiali sono valorizzati con il listino della commessa.
- **Editor delle fatture libere**: oggi accetta solo righe scritte a mano; si aggiunge la scelta dell'articolo, senza la quale il listino non avrebbe effetto.
- Il "Prezzo di listino" dell'articolo si chiama a video **Prezzo base**, per non confonderlo con i listini.

La manodopera resta alla tariffa del tipo di lavorazione per tutti i clienti.

## Capabilities

### New Capabilities

- `listini`: anagrafica dei listini, prezzi per articolo e determinazione del prezzo di un articolo.

### Modified Capabilities

- `soggetti`: listino predefinito del cliente.
- `preventivi`: listino del preventivo, proposta, ricalcolo.
- `commesse`: listino della commessa.
- `fatture`: listino della fattura, righe da articolo.
- `consuntivo-commessa`: materiali valorizzati al listino della commessa.

## Impact

- Migration `Listini`: tabelle `ListiniVendita` e `PrezziListinoVendita`; colonna `ListinoId` in `Soggetti`, `Preventivi`, `Commesse`, `Fatture`; colonna `ArticoloId` in `RigheFattura`.
- API: nuove rotte `/gestione/listini`; campi aggiuntivi nelle richieste e risposte di soggetti, preventivi, commesse, fatture e ricerca articoli.
- Frontend: pagine dei listini, voce di menu, scelta del listino negli editor.
- I documenti esistenti restano senza listino (prezzo base) e non cambiano importi.
