## Goals / Non-Goals

**Goals**: giacenza sempre spiegabile dai movimenti; un prelievo in tre tocchi.

**Non-Goals**: più magazzini e ubicazioni, lotti, numeri di serie, lettura di codici con la fotocamera (un lettore USB o
Bluetooth funziona già, perché scrive nel campo di ricerca), LIFO o FIFO.

## Decisions

### D1. Modello

`MovimentoMagazzino` (`IDiAzienda`, solo inserimento)
| Colonna | Tipo | Note |
|---|---|---|
| Id, AziendaId, ArticoloId | int | FK composita |
| Tipo | smallint | Carico 1, Prelievo 2, Reso 3, Rettifica 4, Storno 5 |
| Data | date | non futura |
| Quantita | numeric(10,3) | con segno: positiva se entra |
| CostoUnitario | numeric(12,4) | NULL se sconosciuto |
| Valore | numeric(12,2) | Quantita × CostoUnitario, con segno |
| CommessaId | int | obbligatoria per Prelievo e Reso |
| StornoDiId | int | UNIQUE, solo per Storno |
| CostoMedioDopo, GiacenzaDopo | numeric(12,4), numeric(12,3) | fotografia, per il valore a una data |
| Causale | varchar(200) | obbligatoria per la Rettifica |
| ChiaveClient | uuid | UNIQUE (AziendaId, ChiaveClient) |
| CreatoDaId, CreatoIl | | |

`SaldoMagazzino`: ArticoloId PK, AziendaId, Giacenza numeric(12,3), CostoMedio numeric(12,4) NULL. È un riepilogo dei
movimenti, aggiornato nella stessa transazione con blocco della riga (`SELECT ... FOR UPDATE`). La regola "le giacenze sono la somma
dei movimenti" resta vera e un test la verifica. Alternativa scartata: sommare i movimenti a ogni lettura, perché il
costo medio dipende dall'ordine e andrebbe ricalcolato da capo.

### D2. Costo medio ponderato (`CostoMedio`, puro)
```
carico con giacenza > 0:   cm' = (giacenza × cm + q × costo) / (giacenza + q)
carico con giacenza ≤ 0:   cm' = costo
prelievo:                  esce a cm; cm non cambia
reso da commessa:          rientra al costo medio dei prelievi di quell'articolo su quella commessa, come un carico
rettifica:                 quantità al cm corrente; cm non cambia
storno:                    stessa quantità e stesso costo, di segno opposto
```
Esempio: 4 batterie a 610,00, carico di 2 a 640,00 → cm = (2.440 + 1.280) / 6 = **620,00**. Un prelievo di 1 vale 620,00.

Dopo un carico, `Articolo.Costo` prende il nuovo costo medio. Se il costo medio manca si usa `Articolo.Costo`; se manca anche
quello il movimento resta senza valore e il consuntivo lo segnala.

### D3. Giacenza negativa
È ammessa con avviso: bloccare un prelievo perché nessuno ha registrato l'arrivo fermerebbe l'officina o spingerebbe a non
registrarlo. Gli articoli in negativo compaiono in evidenza nella pagina Magazzino.

### D4. Impegnato e disponibile
```
previsto(commessa, articolo)  = Σ voci di budget Materiale di quell'articolo
prelevato(commessa, articolo) = −Σ movimenti Prelievo, Reso e relativi storni
impegnato(articolo)           = Σ commesse DaIniziare, InLavorazione, Sospesa: max(0, previsto − prelevato)
disponibile                   = giacenza − impegnato
```
Si calcolano in lettura: le commesse aperte insieme sono poche.

### D5. Inventario
Tracciato di importazione `giacenze`: Codice, Quantità contata, Costo unitario facoltativo. Se l'articolo non ha movimenti → Carico
con causale "Inventario iniziale" (il costo serve, altrimenti si usa quello dell'articolo); altrimenti → Rettifica per la
differenza. Il modello scaricato riporta già codici, descrizioni e giacenza attuale.

### D6. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`.

| Metodo | Path |
|---|---|
| GET | /gestione/magazzino (giacenze, impegnato, disponibile, valore; filtri sotto scorta e negativi) |
| GET | /gestione/magazzino/movimenti?articoloId=&commessaId=&dal=&al= |
| POST | /gestione/magazzino/carichi · /gestione/magazzino/rettifiche |
| POST | /gestione/magazzino/movimenti/{id}/storna |
| GET | /gestione/magazzino/valore?data= e versione Excel |
| GET | /commesse/{id}/materiali (tutti i ruoli, senza costi) |
| POST | /commesse/{id}/prelievi · /commesse/{id}/resi `{ righe: [{ articoloId, quantita, chiaveClient }] }` |
| GET | /articoli/cerca?q= (tutti i ruoli: codice, descrizione, unità, giacenza) |

## Risks / Trade-offs

- Un movimento inserito in ritardo è valorizzato al costo medio di quando si inserisce, non di allora.
- Il valore a una data usa la fotografia dell'ultimo movimento con data non successiva. Il criterio per l'inventario fiscale va
  confermato dal commercialista.
