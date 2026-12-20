## Context

In green-sheets `Attrezzatura` ha nome, costo e unità; `TipoAttivita` ha una tariffa facoltativa.
Qui servono prezzo e costo distinti, per calcolare il margine già nel preventivo.

## Goals / Non-Goals

**Goals**: un'anagrafica unica per materiali, servizi e assiemi; ricerca veloce da qualsiasi modulo.

**Non-Goals**: listini multipli o per cliente, varianti di articolo, lotti e numeri di serie.

## Decisions

### D1. Modello

`CategoriaArticolo`: Id, AziendaId, Nome varchar(60), CategoriaPadreId int NULL, Ordine smallint,
Attivo. UNIQUE (AziendaId, CategoriaPadreId, lower(Nome)) tra le attive, con NULLS NOT DISTINCT.
Massimo due livelli: una categoria con padre non può essere padre.

`AliquotaIva`: Id, AziendaId, Codice varchar(10), Descrizione varchar(60), Percentuale
numeric(5,2), Natura varchar(4) NULL, RiferimentoNormativo varchar(100) NULL, Predefinita bool,
Attivo. CHECK: Natura valorizzata se e solo se Percentuale = 0. Una sola predefinita per azienda.

`TipoLavorazione`: Id, AziendaId, Nome varchar(60), TariffaOraria numeric(12,2), CostoOrarioStandard
numeric(12,4), AliquotaIvaId, Ordine, Attivo.

`Articolo`
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id, AziendaId | int | PK; UNIQUE (AziendaId, Id) |
| Codice | varchar(30) | NOT NULL, UNIQUE (AziendaId, lower(Codice)) |
| Descrizione | varchar(200) | NOT NULL |
| DescrizioneEstesa | varchar(2000) | NULL, per il preventivo |
| Tipo | smallint | Materiale = 1, Servizio = 2, Assieme = 3 |
| CategoriaId | int | NULL, FK composita |
| UnitaMisuraId | int | NOT NULL, FK composita |
| PrezzoListino | numeric(12,2) | NOT NULL, CHECK >= 0 |
| Costo | numeric(12,4) | NULL = sconosciuto, CHECK >= 0 |
| AliquotaIvaId | int | NOT NULL, FK composita |
| PesoKg | numeric(10,3) | NULL |
| CodiceBarre | varchar(30) | NULL |
| GestitoAMagazzino | bool | solo per Materiale |
| ScortaMinima | numeric(10,3) | NULL |
| Attivo + audit | | |

Indice GIN `pg_trgm` su codice e descrizione senza accenti. Il codice è unico anche tra i
disattivati: un codice riusato confonderebbe i documenti vecchi.

`Costo` nullo è diverso da 0: distinte e preventivi segnalano "costo mancante" invece di
mostrare un margine falso. Con `add-magazzino` il costo medio ponderato lo aggiornerà.

### D2. Formule
- Margine % = (PrezzoListino − Costo) / PrezzoListino × 100; assente se il prezzo è 0 o il costo manca.
- Nuovo prezzo = arrotonda(PrezzoListino × (1 + p / 100), passo), con passo 0,01, 0,10, 0,50 o 1,00.

### D3. Endpoint
| Metodo | Path |
|---|---|
| GET, POST | /gestione/articoli |
| GET, PUT, DELETE | /gestione/articoli/{id} |
| GET | /gestione/articoli/cerca?q= (massimo 20, per i campi di scelta) |
| POST | /gestione/articoli/aggiorna-listino `{ categoriaId?, percentuale, passo, applica }` |
| GET, POST, PUT, DELETE | /gestione/categorie-articolo |
| GET | /gestione/tipi-lavorazione, /gestione/aliquote-iva |
| POST, PUT, DELETE | /admin/tipi-lavorazione, /admin/aliquote-iva |

`aggiorna-listino` con `applica: false` restituisce l'anteprima; con `true` richiede l'impronta
dell'anteprima e risponde 409 se nel frattempo i prezzi sono cambiati.

### D4. Dati iniziali
Aliquote 22%, 10%, 4%; quelle senza imposta le aggiunge l'azienda con il commercialista.
Tipi di lavorazione: Progettazione, Falegnameria, Impianto elettrico, Impianto idrico, Impianto
gas, Montaggio, Manutenzione, con tariffa 0 da completare.

### D5. Import da Odoo
Da Odoo si esporta l'elenco prodotti in Excel e si copiano le colonne nel modello. Le categorie
assenti si creano alla conferma, dopo averle mostrate in anteprima; le unità assenti sono un errore.

## Risks / Trade-offs

- Le descrizioni di Odoo possono essere disordinate: conviene importare solo gli articoli usati
  nell'ultimo anno.
- Tariffe iniziali a 0: il preventivo avvisa quando si usa una lavorazione senza tariffa.
