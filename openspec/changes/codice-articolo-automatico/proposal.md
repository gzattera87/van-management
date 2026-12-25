## Why

Il codice articolo si scrive a mano: costa tempo, produce codici disomogenei e doppioni. Gli articoli in arrivo da Odoo,
poi, un codice non ce l'hanno. Conviene fissare la regola prima di importarli, perché dopo i codici finiscono nei documenti.

## What Changes

- **Prefisso di categoria**: ogni categoria e sottocategoria ha un prefisso obbligatorio, da 1 a 6 lettere, unico
  nell'azienda. Si può cambiare finché non è stato usato in un codice.
- **Codice automatico**: alla creazione l'app assegna prefisso + numeratore della categoria, che parte da 1, su 10 cifre
  riempite a sinistra con zeri: `ELETTR0000000001`. Il codice non si scrive e non si cambia più.
- **BREAKING** `codice` esce dalla richiesta di creazione e modifica dell'articolo; `prefisso` è obbligatorio in quella
  della categoria.
- **Categoria obbligatoria** per i nuovi articoli: senza, non c'è prefisso.
- **BREAKING** Importazione degli articoli: sparisce la colonna Codice, Categoria diventa obbligatoria e deve esistere già.
  Ogni riga valida crea un articolo nuovo: senza codice nel file non c'è più il controllo "già presente".
- **Articoli simili**: mentre si scrive la descrizione di un nuovo articolo, l'app mostra quelli che si chiamano in modo simile,
  per non creare doppioni. Avvisa, non blocca.
- **BREAKING** Importazione delle categorie: nuova colonna obbligatoria Prefisso.
- I codici degli articoli esistenti non cambiano. Le categorie esistenti ricevono un prefisso ricavato dal nome.
- Il convertitore `strumenti/migrazione-odoo` si adegua ai nuovi modelli.

## Capabilities

### New Capabilities

Nessuna.

### Modified Capabilities

- `articoli`: codice assegnato dal sistema, categoria obbligatoria, prefisso delle categorie, ricerca dei simili, regole
  d'importazione.
- `import-excel`: colonna Prefisso nel modello delle categorie.

## Impact

- Database: migration `CodiceArticoloAutomatico` con `Prefisso` e `UltimoNumero` in `CategorieArticolo`.
- API: nuova `GET /gestione/articoli/simili`; cambiano `/gestione/articoli`, `/gestione/categorie-articolo`, importazioni `articoli` e `categorie`.
- Frontend: schede articolo e categorie, modelli TypeScript, importazione.
- Test: quelli che creano articoli con un codice scelto o senza categoria vanno adeguati.
- Da applicare dopo aver chiuso `price-lists`, che tocca le stesse pagine e aggiunge la migration `Listini`, e prima di
  importare gli articoli da Odoo.
