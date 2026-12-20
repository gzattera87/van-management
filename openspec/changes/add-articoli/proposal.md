## Why

Articoli, servizi e tariffe di manodopera sono la base di distinte, preventivi, magazzino e
fatture. Oggi stanno in Odoo: vanno ricreati in modo semplice e importati senza ribatterli.

## What Changes

- **Articoli**: codice, descrizione, tipo (Materiale, Servizio, Assieme), categoria, unità di
  misura, prezzo di listino, costo, aliquota IVA, peso, gestione a magazzino e scorta minima.
- **Categorie** configurabili su due livelli.
- **Tipi di lavorazione**: tariffa di vendita e costo orario standard (elettrico, falegnameria,
  idraulica, gas, montaggio...).
- **Aliquote IVA** configurabili, con natura per le operazioni senza imposta.
- **Aggiornamento del listino in percentuale**, per categoria, con anteprima.
- **Import da Excel**, partendo dall'esportazione di Odoo.

Le giacenze arrivano con `add-magazzino`: qui si imposta solo se l'articolo è gestito a magazzino.

## Capabilities

### New Capabilities

- `articoli`: anagrafica, categorie, listino, importazione.
- `tipi-lavorazione`: tariffe e costi standard della manodopera.
- `aliquote-iva`: aliquote usate nei documenti.

## Impact

- Migration: `CategoriaArticolo`, `Articolo`, `TipoLavorazione`, `AliquotaIva`.
- `Articolo` nasce da `Attrezzatura` e `TipoLavorazione` da `TipoAttivita` del tag
  `origine-green-sheets`.
