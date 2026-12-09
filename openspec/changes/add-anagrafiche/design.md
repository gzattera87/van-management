## Context

Le anagrafiche sono piccole (decine di righe) e cambiano di rado. Gli operatori
le leggono a ogni inserimento: conviene un unico endpoint `/cataloghi` che
restituisce tutto in una chiamata, cacheabile dal service worker.

## Decisions

### Tabelle

#### Dipendente (colonne aggiunte)
| Colonna | Tipo | Vincoli |
|---|---|---|
| (AziendaId, UtenteId, … già presenti) | | |
| CostoOrario | numeric(10,2) | NULL; CHECK (CostoOrario >= 0); obbligatorio se RegistraOre (validazione) |
| CostoInternoOrario | numeric(10,2) | NULL; CHECK >= 0 |
| ModificatoDaId | int | NULL, FK → Dipendente |

#### TipoAttivita
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| Nome | varchar(60) | NOT NULL |
| Ordine | smallint | NOT NULL default 0 |
| TariffaOraria | numeric(10,2) | NULL; CHECK >= 0 |
| Attivo | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AziendaId, lower(Nome)) WHERE Attivo; UNIQUE (AziendaId, Id).

#### Attrezzatura
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| Nome | varchar(80) | NOT NULL |
| TipoCosto | smallint | NOT NULL (Orario=1, Unitario=2) |
| Costo | numeric(10,2) | NOT NULL; CHECK >= 0 |
| UnitaMisura | varchar(15) | NOT NULL ('h' se Orario) |
| Ordine | smallint | NOT NULL default 0 |
| Attivo | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AziendaId, lower(Nome)) WHERE Attivo; UNIQUE (AziendaId, Id).
Si tiene un'unica tabella per attrezzature e materiali: dal punto di vista del
calcolo sono identici (quantità × costo); la distinzione utile è solo il tipo di costo.

#### Mezzo
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| Nome | varchar(60) | NOT NULL |
| Targa | varchar(10) | NULL |
| CostoKm | numeric(6,3) | NULL; CHECK >= 0 |
| Attivo | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indice: UNIQUE (AziendaId, Id).

#### Azienda (colonne aggiunte)
| Colonna | Tipo | Default |
|---|---|---|
| CostoKmPredefinito | numeric(6,3) NOT NULL | 0.400 |
| AliquotaIva | numeric(4,2) NOT NULL | 22.00 |
| ArrotondamentoMinuti | smallint NOT NULL, CHECK IN (5,10,15,30) | 15 |
| ContaAndataRitorno | boolean NOT NULL | true |

### Cancellazione
`DELETE` su un'anagrafica: se referenziata da un intervento → `Attivo = false`
e 200 con `{ disattivato: true }`; altrimenti cancellazione fisica e 204.
Finché non esistono gli interventi (change `add-interventi`) si cancella sempre;
la verifica viene aggiunta in quella change tramite `IVerificaUtilizzo`.

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/cataloghi | Operatore e Admin: `{ attivita[], attrezzature[], mezzi[], passoMinuti }`, solo attivi, senza prezzi; header `ETag` |
| GET/POST | /api/v1/aziende/{aziendaId}/admin/dipendenti | lista (anche disattivi, filtro `?attivi=`), creazione |
| GET/PUT | /api/v1/aziende/{aziendaId}/admin/dipendenti/{id} | dettaglio, modifica |
| POST | /api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/disattiva · /riattiva | |
| GET/POST | /api/v1/aziende/{aziendaId}/admin/tipi-attivita | |
| PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/tipi-attivita/{id} | |
| PUT | /api/v1/aziende/{aziendaId}/admin/tipi-attivita/ordine | `{ ids: [] }` riordino drag&drop |
| GET/POST | /api/v1/aziende/{aziendaId}/admin/attrezzature | |
| PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/attrezzature/{id} | |
| GET/POST | /api/v1/aziende/{aziendaId}/admin/mezzi | |
| PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/mezzi/{id} | |
| GET/PUT | /api/v1/aziende/{aziendaId}/admin/impostazioni | |

Esempio `POST /api/v1/aziende/{aziendaId}/admin/attrezzature`:
```json
{ "nome": "Conferimento verde", "tipoCosto": "Unitario", "costo": 35.00, "unitaMisura": "viaggio" }
```

### Dati iniziali (implementazione di `IDatiInizialiAzienda`)
Eseguiti alla creazione di ogni azienda; per l'azienda già esistente al momento
della migration, uno script nella migration li inserisce se l'azienda non ha attività.
Attività: elenco della spec. Attrezzature: Tosaerba (Orario 4,00), Trattorino
rasaerba (Orario 10,00), Decespugliatore (Orario 5,00), Tagliasiepi (Orario 4,00),
Motosega (Orario 5,00), Soffiatore (Orario 3,00), Cippatrice (Orario 25,00),
Piattaforma aerea (Orario 30,00), Conferimento verde (Unitario 35,00 viaggio),
Terriccio (Unitario 8,00 sacco). Valori indicativi: l'amministratore li corregge.

### Frontend
- Scheda "Anagrafiche" con segmenti Dipendenti · Attività · Attrezzature · Mezzi;
  liste `ion-list` con ricerca, toggle "mostra disattivati", modale di modifica.
- Riordino attività e attrezzature con `ion-reorder` (l'ordine è quello dei chip
  nell'inserimento rapido).
- `CataloghiService` con cache in memoria + localStorage e revalidazione via ETag.

## Risks / Trade-offs

- Tariffa per attività che prevale su quella del dipendente: regola semplice e
  prevedibile; listini diversi per cliente restano fuori (eventuale change futura).
