## 1. Backend

- [x] 1.1 Entità `CategoriaArticolo`, `AliquotaIva`, `TipoLavorazione`, `Articolo`
- [x] 1.2 Migration `Articoli` con indici, `pg_trgm`, `unaccent`
- [x] 1.3 Dati iniziali di aliquote e lavorazioni
- [x] 1.4 CRUD categorie, con limite di due livelli
- [x] 1.5 CRUD aliquote e tipi di lavorazione
- [x] 1.6 CRUD articoli, elenco filtrato, ricerca rapida
- [x] 1.7 Aggiornamento del listino con anteprima
- [x] 1.8 Tracciato di importazione articoli con creazione delle categorie

## 2. Frontend

- [x] 2.1 Elenco articoli con filtri per tipo e categoria
- [x] 2.2 Scheda articolo con margine calcolato
- [x] 2.3 Pagina Configurazione: categorie, unità, lavorazioni, aliquote
- [x] 2.4 Aggiornamento del listino con confronto prima/dopo
- [x] 2.5 Importazione articoli

## 3. Test

- [x] 3.1 Codice duplicato, anche su articolo disattivato → 409
- [x] 3.2 Margine con costo assente, prezzo 0, margine negativo
- [x] 3.3 Aggiornamento del listino: arrotondamenti e conflitto
- [x] 3.4 Natura IVA obbligatoria solo con percentuale 0
- [x] 3.5 Isolamento tra aziende e permessi dei tre ruoli
- [x] 3.6 Import con categorie nuove e unità sconosciuta
- [x] 3.7 e2e: crea un articolo e trovalo dalla ricerca
