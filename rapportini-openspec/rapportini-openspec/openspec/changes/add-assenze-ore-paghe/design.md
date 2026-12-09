## Decisions

### Assenza
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| DipendenteId | int | NOT NULL; FK composita (AziendaId, DipendenteId) → Dipendente |
| Data | date | NOT NULL |
| Tipo | smallint | NOT NULL (Ferie=1, Permesso=2, Malattia=3, Maltempo=4, Infortunio=5, Altro=6) |
| GiornataIntera | boolean | NOT NULL |
| Minuti | int | NULL; obbligatorio e > 0 se non GiornataIntera |
| Note | varchar(300) | NULL |
| ChiaveClient | uuid | NULL, UNIQUE parziale (se `add-offline` è già applicata) |
| CreatoDaId / ModificatoDaId | int | FK, NOT NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: (AziendaId, DipendenteId, Data); UNIQUE (DipendenteId, Data) WHERE GiornataIntera.

Ore convenzionali di una giornata intera: colonna `Azienda.OreGiornata` (default 8), per azienda.
Le festività riusano il calcolatore di `VerificaMeseService`.

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/assenze?dal=&al= | proprie |
| POST/PUT/DELETE | /api/v1/aziende/{aziendaId}/assenze[/{id}] | proprie |
| GET/POST | /api/v1/aziende/{aziendaId}/admin/assenze | `POST { dipendenteId, dal, al, tipo, giornataIntera, minuti, note }` |
| PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/assenze/{id} | |
| GET | /api/v1/aziende/{aziendaId}/admin/prospetto-ore?anno=&mese= | `{ giorni[], dipendenti: [ { id, nome, celle: [ { data, minutiLavorati, assenze: [ {tipo, minuti} ] } ], totali } ] }` |
| GET | /api/v1/aziende/{aziendaId}/admin/prospetto-ore/excel?anno=&mese= | xlsx |

### Frontend
- Scheda Oggi: menu "+" con due voci, "Intervento" e "Assenza"; card assenza in testa alla giornata.
- Storico: giorni con assenza colorati per tipo.
- Admin › Mese: tab "Ore" con la griglia (scroll orizzontale, prima colonna fissa) ed export.
