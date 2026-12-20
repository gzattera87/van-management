## 1. Backend

- [ ] 1.1 Entità `CategoriaArticolo`, `AliquotaIva`, `TipoLavorazione`, `Articolo`
- [ ] 1.2 Migration `Articoli` con indici, `pg_trgm`, `unaccent`
- [ ] 1.3 Dati iniziali di aliquote e lavorazioni
- [ ] 1.4 CRUD categorie, con limite di due livelli
- [ ] 1.5 CRUD aliquote e tipi di lavorazione
- [ ] 1.6 CRUD articoli, elenco filtrato, ricerca rapida
- [ ] 1.7 Aggiornamento del listino con anteprima
- [ ] 1.8 Tracciato di importazione articoli con creazione delle categorie

## 2. Frontend

- [ ] 2.1 Elenco articoli con filtri per tipo e categoria
- [ ] 2.2 Scheda articolo con margine calcolato
- [ ] 2.3 Pagina Configurazione: categorie, unità, lavorazioni, aliquote
- [ ] 2.4 Aggiornamento del listino con confronto prima/dopo
- [ ] 2.5 Importazione articoli

## 3. Test

- [ ] 3.1 Codice duplicato, anche su articolo disattivato → 409
- [ ] 3.2 Margine con costo assente, prezzo 0, margine negativo
- [ ] 3.3 Aggiornamento del listino: arrotondamenti e conflitto
- [ ] 3.4 Natura IVA obbligatoria solo con percentuale 0
- [ ] 3.5 Isolamento tra aziende e permessi dei tre ruoli
- [ ] 3.6 Import con categorie nuove e unità sconosciuta
- [ ] 3.7 e2e: crea un articolo e trovalo dalla ricerca
