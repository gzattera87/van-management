# Migrazione da Odoo

`converti.py` trasforma gli export di Odoo nei file Excel che l'app importa già da **Gestione > Importazioni**.
Non si collega né a Odoo né all'app: ogni dato passa dall'anteprima e dai controlli dell'app.

## 1. Esporta da Odoo

In ogni elenco: vista a lista, seleziona tutti i record (anche quelli oltre la prima pagina), **Azioni > Esporta**,
formato `.xlsx`. Salva i file in `dati/` (esclusa da git) con questi nomi.

| File | Da dove | Opzione "compatibile con l'importazione" |
|---|---|---|
| `clienti.xlsx` | Contatti, filtro clienti | sì |
| `fornitori.xlsx` | Contatti, filtro fornitori | sì |
| `prodotti.xlsx` | Prodotti | no, altrimenti la giacenza non si può scegliere |

Al posto dei primi due va bene un solo `contatti.xlsx` con `customer_rank` e `supplier_rank`.

**Campi di clienti e fornitori:** `name`, `is_company`, `parent_id`, `vat`, `l10n_it_codice_fiscale`, `l10n_it_pa_index`,
`l10n_it_pec_email`, `email`, `phone`, `mobile` (se c'è), `street`, `street2`, `zip`, `city`, `state_id`, `country_id`,
`comment`.

**Campi dei prodotti:** `name`, `default_code`, `type`, `is_storable` (da Odoo 18), `categ_id`, `uom_id`, `list_price`,
`standard_price`, `taxes_id`, `weight`, `barcode`, `description_sale`, `qty_available`, `bom_count` (se usate Produzione).
Se gli articoli hanno varianti, esporta dalle varianti e aggiungi `product_template_variant_value_ids`.

Con la modalità sviluppatore attiva, Odoo mostra il nome tecnico accanto all'etichetta. Il convertitore riconosce sia i
nomi tecnici sia le etichette più comuni; le colonne che non riconosce le elenca.

## 2. Converti

Serve Python 3.10 o successivo.

```powershell
pip install openpyxl
python converti.py
```

In `dati/pronti/` trovi i file numerati e `da-controllare.xlsx`, con le righe **escluse** e quelle **da verificare**.
Correggi in Odoo e riesporta, oppure completa `mappa.json`, poi rilancia. Esempio (i valori vanno decisi da voi):

```json
{
  "unita": { "Tanica 5L": "tan" },
  "iva": { "0% Art.15": "ART15" },
  "paesi": { "Principality of Andorra": "AD" },
  "colonne": { "Prezzo pubblico": "list_price" }
}
```

Le sigle e i codici IVA indicati qui devono esistere già nell'app.

## 3. Carica nell'app, in quest'ordine

`0-unita-misura` (se c'è), `1-clienti`, `2-fornitori`, `3-articoli`, `4-giacenze`. I file oltre 2000 righe sono divisi
in parti. L'app riconosce ciò che è già presente e non lo aggiorna.

`4-giacenze` va caricato per ultimo, lo stesso giorno in cui si smette di usare il magazzino di Odoo. Meglio ancora una
conta fisica: se la fate, usate il modello dell'app e saltate questo file.

## Come vengono tradotti i dati

- Un valore non valido (partita IVA, CAP, PEC...) non blocca il soggetto: finisce nelle note e nel rapporto.
- Nome e cognome dei privati si ricavano dal codice fiscale; senza, l'ultima parola è il cognome e va verificato.
- Un articolo senza riferimento interno riceve un codice `OD-...`. Un costo a 0 diventa vuoto, cioè sconosciuto.
- Le categorie passano a due livelli: la prima e l'ultima.

## Cosa non passa da qui

Persone di riferimento, listini dei fornitori, distinte base, veicoli, preventivi e fatture: l'app non ha un importatore.
Le fatture vanno scaricate da Odoo in XML e PDF prima della disdetta e si imposta l'ultimo numero usato
(change `verifica-xml-fatture`).
