# Migrazione da Odoo

`converti.py` trasforma gli export di Odoo nei file Excel che l'app importa già da **Gestione > Importazioni**.
Non si collega né a Odoo né all'app: ogni dato passa dall'anteprima e dai controlli dell'app.

## 1. Esporta da Odoo

Nel menu Contatti e poi in Prodotti: vista a lista, **senza raggruppamenti**, spunta la casella in testa all'elenco,
clicca "Seleziona tutti" se compare (altrimenti esce solo la prima pagina, cioè 80 righe), poi **Azioni > Esporta**.

Nella finestra lascia **senza spunta** "È un aggiornamento dati (compatibile con l'importazione)", per entrambi i file:
con la spunta la giacenza non compare. Poi scegli `.xlsx` e porta
a destra i campi delle tabelle. Se un campo ha la freccia dei sottocampi, prendi il campo principale. L'ordine non conta.
Salva i file in `dati/` (esclusa da git) come `contatti.xlsx` e `prodotti.xlsx`.

**Per trovarli in fretta:** aggiungi `?debug=1` all'indirizzo di Odoo, prima dell'eventuale `#`
(`https://nome.odoo.com/odoo?debug=1` oppure `https://nome.odoo.com/web?debug=1#...`). La finestra mostra allora il nome
tecnico accanto all'etichetta, per esempio "Partita IVA (vat)", e la ricerca accetta anche il nome tecnico.
Non servono le API.

Le etichette sono quelle dell'interfaccia italiana, prese dalle traduzioni ufficiali di Odoo 17, 18 e 19. Dove cambiano,
la versione è indicata tra parentesi; la tua si legge in fondo alla pagina Impostazioni di Odoo.

### contatti.xlsx

| Etichetta in Odoo | Nome tecnico | Serve? |
|---|---|---|
| **Nome** | `name` | obbligatorio |
| È un'azienda | `is_company` | importante |
| **Livello cliente** | `customer_rank` | obbligatorio |
| **Livello venditore** | `supplier_rank` | obbligatorio |
| Azienda correlata (19: Azienda collegata) | `parent_id` | importante |
| Partita IVA | `vat` | importante |
| Codice fiscale | `l10n_it_codice_fiscale` | importante |
| Codice destinatario (19: Codice Destinatario (SDI)) | `l10n_it_pa_index` | importante |
| PEC destinatario (17: E-mail PEC) | `l10n_it_pec_email` | facoltativo |
| E-mail | `email` | facoltativo |
| Telefono | `phone` | facoltativo |
| Cellulare (assente in 19) | `mobile` | facoltativo |
| Indirizzo | `street` | facoltativo |
| Indirizzo 2 | `street2` | facoltativo |
| CAP | `zip` | facoltativo |
| Città | `city` | facoltativo |
| Stato/Provincia (19: Provincia) | `state_id` | facoltativo |
| Nazione | `country_id` | facoltativo |
| Note | `comment` | facoltativo |

Codice fiscale, codice destinatario e PEC ci sono solo con la fatturazione elettronica italiana installata.

Se i due "Livello" non ci sono, fai due export filtrati, `clienti.xlsx` e `fornitori.xlsx`, al posto di `contatti.xlsx`.

### prodotti.xlsx

| Etichetta in Odoo | Nome tecnico | Serve? |
|---|---|---|
| **Nome** | `name` | obbligatorio |
| Riferimento interno | `default_code` | facoltativo |
| **Prezzo di vendita** | `list_price` | obbligatorio |
| **Unità di misura (19: Unità)** | `uom_id` | obbligatorio |
| Costo | `standard_price` | importante |
| Imposte vendite (17: Imposte cliente) | `taxes_id` | importante |
| Tipologia prodotto | `type` (17: `detailed_type`) | importante |
| Traccia magazzino (assente in 17) | `is_storable` | importante |
| Quantità giacenza fisica | `qty_available` | importante |
| Categoria prodotto | `categ_id` | importante |
| Descrizione vendite | `description_sale` | facoltativo |
| Peso | `weight` | facoltativo |
| Codice a barre | `barcode` | facoltativo |
| N. distinta base | `bom_count` | solo con Produzione |
| Valori variante | `product_template_variant_value_ids` | solo dall'elenco varianti |

Se manca un campo non obbligatorio, saltalo: il convertitore segnala l'assenza di quelli importanti. Se un'etichetta è
diversa (personalizzazioni, altre versioni), associala in `mappa.json`, sezione `colonne`.

## 2. Converti

Serve Python 3.10 o successivo. Se `python` o `pip` non sono riconosciuti, installalo e poi **riapri PowerShell**:

```powershell
winget install Python.Python.3.13
```

Poi, dalla cartella `strumenti/migrazione-odoo`:

```powershell
py -m pip install openpyxl
py converti.py
```

In `dati/pronti/` trovi i file numerati e `da-controllare.xlsx`, con le righe **escluse** e quelle **da verificare**.
Correggi in Odoo e riesporta, oppure completa `mappa.json`, poi rilancia. Esempio (i valori vanno decisi da voi):

```json
{
  "unita": { "Tanica 5L": "tan" },
  "iva": { "0% Art.15": "ART15" },
  "paesi": { "Principality of Andorra": "AD" },
  "colonne": { "Prezzo pubblico": "list_price" },
  "categoria_predefinita": "Da classificare",
  "prefissi": {
    "Elettrico": "ELETTR",
    "Elettrico / Batterie": "BATT",
    "Da classificare": "VARIE"
  }
}
```

Le sigle e i codici IVA indicati qui devono esistere già nell'app.

### Categorie e prefissi

Nell'app il codice di un articolo è il prefisso della sua categoria seguito da un numero (`BATT0000000001`), quindi:

- in `prefissi` serve una voce per ogni categoria e sottocategoria usata, superiori comprese: da 1 a 6 lettere dalla A
  alla Z, tutte diverse. Se ne mancano, il convertitore si ferma senza scrivere nulla e le elenca, pronte da copiare;
- un articolo senza categoria in Odoo prende `categoria_predefinita` (anche lei vuole il suo prefisso); se non è
  indicata, resta fuori ed è elencato tra le righe escluse. Meglio sistemare le categorie in Odoo prima di esportare.

Scegliete i prefissi con calma: dopo il primo articolo non si cambiano più.

## 3. Carica nell'app, in quest'ordine

`0-unita-misura` (se c'è), `1-clienti`, `2-fornitori`, `3-categorie`, `4-articoli`. I file oltre 2000 righe sono divisi
in parti, da caricare in ordine. Unità, soggetti e categorie già presenti sono riconosciuti e non aggiornati.

**`4-articoli` va caricato una volta sola:** il codice lo assegna l'app, quindi ricaricando il file gli articoli si
creano di nuovo.

Le **giacenze** non passano dal convertitore, perché i codici si conoscono solo dopo l'importazione degli articoli: si
usa il modello dell'inventario dell'app, lo stesso giorno in cui si smette di usare il magazzino di Odoo, meglio con
una conta fisica. Le quantità che risultavano in Odoo sono in `da-controllare.xlsx`.

## Come vengono tradotti i dati

- Un valore non valido (partita IVA, CAP, PEC...) non blocca il soggetto: finisce nelle note e nel rapporto.
- Nome e cognome dei privati si ricavano dal codice fiscale; senza, l'ultima parola è il cognome e va verificato.
- Il codice articolo lo assegna l'app. Il riferimento interno di Odoo, se c'è, finisce in fondo alla descrizione estesa
  (quella che il preventivo mostra). Un costo a 0 diventa vuoto, cioè sconosciuto.
- Le categorie passano a due livelli: la prima e l'ultima, tolta la radice di Odoo ("Tutti", "Beni").
- Dai nomi dei privati si tolgono i titoli iniziali come "Sig.".

## Cosa non passa da qui

Persone di riferimento, listini dei fornitori, distinte base, veicoli, preventivi e fatture: l'app non ha un importatore.
Le fatture vanno scaricate da Odoo in XML e PDF prima della disdetta e si imposta l'ultimo numero usato
(change `verifica-xml-fatture`).
