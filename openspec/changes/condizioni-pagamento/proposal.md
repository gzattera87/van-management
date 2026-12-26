# Proposal

## Why

Oggi l'app conosce un solo termine di pagamento per tutta l'azienda ("30 giorni dalla fattura") e quattro modalità fisse, sempre proposte come bonifico. Accordi
normali come "30/60 giorni fine mese" o "Ri.Ba. a 60" vanno ricordati a memoria e le scadenze corrette a mano. Odoo li gestisce, e l'app lo sostituisce.

## What Changes

- **Condizioni di pagamento**: anagrafica con una o più rate, ciascuna con percentuale, giorni e "fine mese" (rimessa diretta, 30 giorni, 30/60 fine mese...). Una è la predefinita.
- **Modalità di pagamento**: anagrafica (bonifico, contanti, carta, Ri.Ba., assegno...) con il codice richiesto dalla fattura elettronica. Una è la predefinita.
- **Sul soggetto**: condizione e modalità abituali, distinte tra vendita e acquisto.
- **Sul preventivo**: condizione e modalità proposte dal cliente e riportate nel PDF. Il testo libero di oggi resta, per accordi come "30% alla conferma".
- **Sulla fattura**: proposte dal preventivo o dal cliente. Prima dell'emissione si vedono le scadenze calcolate e si possono correggere.
- **Fatture dei fornitori**: se le scadenze non sono indicate, né a mano né nel file, si calcolano dalla condizione del fornitore.
- **Scadenzario**: ogni scadenza mostra la modalità prevista, proposta quando si registra il pagamento.
- **BREAKING** (solo interno): "Giorni di pagamento predefiniti" sparisce dalle Impostazioni, sostituito dalla condizione predefinita. Il valore attuale si converte da solo.

## Capabilities

### New Capabilities

- `condizioni-pagamento`: anagrafica delle condizioni, rate e calcolo delle scadenze.
- `modalita-pagamento`: anagrafica delle modalità e codice per la fattura elettronica.

### Modified Capabilities

- `soggetti`: condizione e modalità abituali, di vendita e di acquisto.
- `preventivi`: condizione e modalità del preventivo.
- `fatture`: condizione e modalità della fattura; scadenze calcolate dalla condizione.
- `fattura-elettronica`: dati di pagamento con più rate e tutte le modalità.
- `fatture-fornitori`: scadenze dalla condizione del fornitore quando mancano.
- `scadenzario`: modalità prevista su ogni scadenza.
- `impostazioni-azienda`: tolti i giorni di pagamento predefiniti.

## Impact

- Migration `CondizioniPagamento`: tre tabelle nuove; colonne su `Soggetti`, `Preventivi`, `Fatture`; tolta `Aziende.GiorniPagamento` dopo la conversione.
- API: nuove rotte `/condizioni-pagamento` e `/modalita-pagamento`; campi in più su soggetti, preventivi, fatture e scadenze.
- Frontend: due pagine in Configurazione, scelte nella scheda del soggetto e negli editor, scadenze nella fattura.
- Gli importi e le scadenze dei documenti già emessi non cambiano.
- **Fuori da questa change**: piano dei conti (change `piano-dei-conti`), file Ri.Ba. per la banca, sconto per pagamento anticipato, interessi di mora, ritenuta d'acconto.
