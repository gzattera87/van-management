## Context

5 persone × ~2-4 interventi al giorno × ~22 giorni ≈ 300-400 interventi al mese:
volumi minimi, nessun problema di prestazioni. Il punto critico è la correttezza
degli importi e la riservatezza dei prezzi verso gli operatori.

## Decisions

### Tabelle

#### Intervento
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| DipendenteId | int | NOT NULL; FK composita (AziendaId, DipendenteId) → Dipendente(AziendaId, Id) |
| Data | date | NOT NULL |
| ClienteId | int | NOT NULL; FK composita (AziendaId, ClienteId) → Cliente |
| IndirizzoClienteId | int | NOT NULL; FK composita (AziendaId, ClienteId, IndirizzoClienteId) → IndirizzoCliente(AziendaId, ClienteId, Id) |
| MezzoId | int | NULL; FK composita (AziendaId, MezzoId) → Mezzo (MATCH SIMPLE: ignorata se NULL) |
| KmManuali | numeric(8,1) | NULL; CHECK >= 0 |
| Note | varchar(1000) | NULL |
| MinutiTotali | int | NOT NULL (somma righe) |
| KmTrasferta | numeric(8,1) | NULL |
| CostoKmApplicato | numeric(6,3) | NULL |
| DistanzaMancante | boolean | NOT NULL default false |
| ImportoManodopera | numeric(12,2) | NOT NULL |
| ImportoAttrezzature | numeric(12,2) | NOT NULL |
| ImportoTrasferta | numeric(12,2) | NOT NULL |
| ImportoTotale | numeric(12,2) | NOT NULL |
| CreatoDaId / ModificatoDaId | int | FK → Dipendente, NOT NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: (AziendaId, DipendenteId, Data); (AziendaId, Data, ClienteId); (ClienteId); UNIQUE (AziendaId, Id).

#### RigaAttivita
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| InterventoId | int | FK → Intervento ON DELETE CASCADE, NOT NULL |
| TipoAttivitaId | int | FK → TipoAttivita, NOT NULL |
| Minuti | int | NOT NULL; CHECK (Minuti > 0) |
| Descrizione | varchar(200) | NULL |
| TariffaApplicata | numeric(10,2) | NOT NULL |
| Importo | numeric(12,2) | NOT NULL |
| Ordine | smallint | NOT NULL |

#### UtilizzoAttrezzatura
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| InterventoId | int | FK → Intervento ON DELETE CASCADE, NOT NULL |
| AttrezzaturaId | int | FK → Attrezzatura, NOT NULL |
| Quantita | numeric(10,2) | NOT NULL; CHECK (Quantita > 0) |
| TipoCostoApplicato | smallint | NOT NULL |
| CostoApplicato | numeric(10,2) | NOT NULL |
| Importo | numeric(12,2) | NOT NULL |

Le righe figlie non hanno AziendaId: si leggono sempre tramite l'intervento (già
filtrato). TipoAttivitaId e AttrezzaturaId hanno FK semplici; l'appartenenza
all'azienda è garantita dal validatore, che li cerca con query filtrate.

Indice: UNIQUE (InterventoId, AttrezzaturaId) — la stessa attrezzatura una volta
per intervento (si sommano le quantità).

### Calcolo
Classe pura in `Rapportini.Domain`:
```csharp
public sealed class CalcolatoreImporti
{
    public RisultatoCalcolo Calcola(InterventoDaCalcolare i, ListinoCorrente listino);
}
```
`ListinoCorrente` è caricato una volta per richiesta, sempre dall'azienda corrente (dipendente, attività,
attrezzature, mezzo, indirizzo, cliente, impostazioni). Formule:
```
tariffa(riga)        = TipoAttivita.TariffaOraria ?? Dipendente.CostoOrario
importo(riga)        = round(Minuti / 60m * tariffa, 2)
importo(utilizzo)    = round(Quantita * Costo, 2)
km                   = Mezzo == null ? 0
                     : KmManuali ?? Indirizzo.DistanzaKm * (ContaAndataRitorno ? 2 : 1)   // null se distanza mancante
costoKm              = Mezzo.CostoKm ?? Impostazioni.CostoKmPredefinito
importo(trasferta)   = Cliente.AddebitaTrasferta && km != null ? round(km * costoKm, 2) : 0
totale               = Σ righe + Σ utilizzi + trasferta
```
Arrotondamento `MidpointRounding.AwayFromZero`. Test con casi tabellari (theory).

Lo stesso calcolatore viene riusato dal ricalcolo di fine mese.

### Punti di estensione
- `IStatoPeriodo.PuoModificare(DateOnly data, RuoloDipendente ruolo)`: in questa
  change restituisce sempre true. `add-chiusura-mensile` lo implementa.
- `IVerificaUtilizzo`: implementato con `EXISTS` sulle tabelle degli interventi.
- Unione clienti (`add-clienti`): aggiornamento `ClienteId` degli interventi.

### Endpoint operatore (DTO senza importi)
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/interventi?dal=&al= | propri; max 62 giorni |
| GET | /api/v1/aziende/{aziendaId}/interventi/{id} | proprio, altrimenti 404 |
| POST | /api/v1/aziende/{aziendaId}/interventi | crea per sé |
| PUT | /api/v1/aziende/{aziendaId}/interventi/{id} | sostituisce righe e utilizzi |
| DELETE | /api/v1/aziende/{aziendaId}/interventi/{id} | |
| GET | /api/v1/aziende/{aziendaId}/interventi/riepilogo-mese?anno=&mese= | `{ giorni: [ { data, minuti, clienti[] } ], minutiTotali }` |

Request di creazione:
```json
{
  "data": "2026-12-09",
  "clienteId": 12, "indirizzoClienteId": 41,
  "mezzoId": 2, "kmManuali": null, "note": "Siepe lato strada",
  "attivita":   [ { "tipoAttivitaId": 1, "minuti": 120 }, { "tipoAttivitaId": 2, "minuti": 90, "descrizione": "lauro" } ],
  "attrezzature": [ { "attrezzaturaId": 1, "quantita": 2 }, { "attrezzaturaId": 9, "quantita": 1 } ]
}
```
Response operatore: stessi campi + `id`, `minutiTotali`, nomi descrittivi, `avvisi[]`
(es. `"oltre-10-ore"`).

### Endpoint amministratore (DTO con importi)
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/admin/interventi?anno=&mese=&dipendenteId=&clienteId=&anomalie= | paginato, con totali |
| GET/PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/interventi/{id} | |
| POST | /api/v1/aziende/{aziendaId}/admin/interventi | `dipendenteId` obbligatorio |

### Frontend
- **Oggi**: selettore data (frecce giorno precedente/successivo), card per
  intervento (cliente, indirizzo, attività con durate, attrezzature, mezzo),
  totale ore in alto, FAB "+".
- **Modulo intervento** (pagina, non modale, per lo spazio su smartphone):
  1. Cliente: `ion-searchbar` su elenco locale; indirizzo preselezionato (predefinito
     o unico), cambiabile;
  2. Attività: riga = select attività + stepper durata (± passo, tocco lungo
     ± 1 h), "Aggiungi attività";
  3. Attrezzature: elenco con quantità; per le orarie la quantità proposta è il
     totale delle attività;
  4. Mezzo: segment con i mezzi + "Nessuno (con un collega)";
  5. Note e km manuali in una sezione "Altro" chiusa di default.
  Pulsante "Salva" sempre visibile in fondo.
- **Storico**: calendario del mese con ore per giorno, tap → giorno.
- **Admin › Mese › Interventi**: tabella filtrabile con importi e badge anomalie.
- Formattazione durate "2 h 30", importi `it-IT` EUR.

## Risks / Trade-offs

- Trasferta per cliente calcolata sempre dalla sede, anche se il dipendente fa
  più clienti in fila: è il criterio "a chiamata" più semplice da spiegare al
  cliente; il giro reale non viene ricostruito.
- Una squadra deve ricordarsi di indicare il mezzo una sola volta: l'app propone
  l'ultimo mezzo usato, e la chiusura mensile segnala le trasferte doppie.
