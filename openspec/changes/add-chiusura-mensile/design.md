## Context

Una volta al mese, un solo utente (il titolare o l'ufficio), spesso da PC.
Volumi: ~400 interventi, ~40 clienti. Tutto si calcola al volo con query
aggregate; si salva uno snapshot solo alla chiusura.

## Decisions

### Tabelle

#### PeriodoMensile
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| Anno | smallint | NOT NULL |
| Mese | smallint | NOT NULL, CHECK 1..12 |
| Stato | smallint | NOT NULL (Aperto=1, InVerifica=2, Chiuso=3) |
| ChiusoIl | timestamptz | NULL |
| ChiusoDaId | int | NULL, FK → Dipendente |
| AnomalieIgnorate | jsonb | NOT NULL default '[]' (chiavi delle anomalie ignorate) |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AziendaId, Anno, Mese); UNIQUE (AziendaId, Id).
Ogni azienda chiude i propri mesi in modo indipendente.

#### RegistroPeriodo
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| PeriodoMensileId | int | FK, NOT NULL |
| DaStato / AStato | smallint | NOT NULL |
| Motivo | varchar(500) | NULL (obbligatorio per Chiuso → InVerifica) |
| DipendenteId | int | FK, NOT NULL |
| CreatoIl | timestamptz | NOT NULL |

#### ReportClienteMese
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | NOT NULL |
| PeriodoMensileId | int | NOT NULL; FK composita (AziendaId, PeriodoMensileId) → PeriodoMensile |
| ClienteId | int | NOT NULL; FK composita (AziendaId, ClienteId) → Cliente |
| Minuti | int | NOT NULL |
| ImportoManodopera / ImportoAttrezzature / ImportoTrasferta | numeric(12,2) | NOT NULL |
| Imponibile | numeric(12,2) | NOT NULL |
| AliquotaIva | numeric(4,2) | NOT NULL |
| Iva | numeric(12,2) | NOT NULL |
| Totale | numeric(12,2) | NOT NULL |
| StatoFatturazione | smallint | NOT NULL (DaFatturare=1, Fatturato=2, NonDaFatturare=3) |
| NumeroFattura | varchar(30) | NULL |
| DataFattura | date | NULL |
| TotaleFatturato | numeric(12,2) | NULL (Totale al momento di "Fatturato") |
| NoteFatturazione | varchar(500) | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indice: UNIQUE (PeriodoMensileId, ClienteId).
Alla richiusura i totali vengono riscritti (upsert); stato, numero, data e
TotaleFatturato restano; l'avviso "Totale cambiato" è `Stato = Fatturato AND Totale <> TotaleFatturato`.
I clienti senza più interventi dopo la riapertura: riga eliminata se DaFatturare,
mantenuta con totali a zero (e avviso) se Fatturato.

### IStatoPeriodo
```csharp
bool PuoModificare(DateOnly data, RuoloDipendente ruolo) => StatoDi(data) switch {
    Aperto => true, InVerifica => ruolo == Amministratore, Chiuso => false };
```
Cache per richiesta, sempre per l'azienda corrente. Usato da interventi; copia giornata e proposte (add-inserimento-rapido) lo useranno allo stesso modo.

### Anomalie
Servizio `VerificaMeseService` con una query per tipo; ogni anomalia ha una
chiave stabile (es. `GiornoSenzaOre:7:2026-11-12`, `TrasfertaDoppia:2:41:2026-11-03`)
per poterla ignorare. GiornoSenzaOre: si generano i giorni lun-ven del mese
(festività nazionali italiane escluse con calcolo locale, Pasqua compresa) fino a
ieri, meno i giorni con interventi del dipendente. PrezziNonAggiornati: confronto
in memoria tra prezzi applicati e `ListinoCorrente` riusando `CalcolatoreImporti`.

### Ricalcolo
`POST /ricalcola?simula=true` → `{ totaleAttuale, totaleNuovo, variazioni: [ { interventoId, data, dipendente, cliente, prima, dopo } ] }`;
`POST /ricalcola` (senza simula) applica in transazione con `SELECT … FOR UPDATE` sul periodo.

### Report
Un unico `ReportClienteBuilder` produce il modello (`ReportCliente`) usato da JSON,
PDF ed Excel, così i tre restano coerenti. IVA calcolata sull'imponibile del
cliente: `round(Imponibile × AliquotaIva / 100, 2)` (aliquota dalle impostazioni
per i mesi aperti, da `ReportClienteMese` per i chiusi).

PDF con QuestPDF (A4, intestazione con ragione sociale, P.IVA e sede dell'azienda corrente, piè di pagina con pagina
n/m e dicitura PROVVISORIO se il mese non è chiuso). Excel con ClosedXML, importi
come numeri con formato `#,##0.00 €`.

### Endpoint (tutti sotto /api/v1/aziende/{aziendaId}/admin/periodi)
| Metodo | Path | Note |
|---|---|---|
| GET | ?anno= | 12 mesi: stato, ore, imponibile, clienti da fatturare |
| GET | /{anno}/{mese} | stato, registro, KPI, anomalie |
| POST | /{anno}/{mese}/avvia-verifica | |
| POST | /{anno}/{mese}/riapri-modifiche | InVerifica → Aperto |
| POST | /{anno}/{mese}/chiudi | `{ confermaAnomalie: bool }` |
| POST | /{anno}/{mese}/riapri | `{ motivo }` Chiuso → InVerifica |
| POST | /{anno}/{mese}/anomalie/{chiave}/ignora | |
| POST | /{anno}/{mese}/ricalcola?simula= | |
| GET | /{anno}/{mese}/clienti | riepilogo per cliente |
| GET | /{anno}/{mese}/clienti/{clienteId} | report JSON |
| GET | /{anno}/{mese}/clienti/{clienteId}/pdf?formato=dettagliato\|sintetico&nascondiTariffe= | application/pdf |
| GET | /{anno}/{mese}/excel | xlsx |
| PUT | /{anno}/{mese}/clienti/{clienteId}/fatturazione | `{ stato, numeroFattura, dataFattura, note }` |

### Frontend — scheda Mese
- Selettore mese (default: il mese precedente fino al 15, poi il corrente).
- Stepper dello stato: Aperto · In verifica · Chiuso con l'azione successiva.
- Card anomalie raggruppate per tipo, link all'intervento o al cliente, "Ignora".
- "Ricalcola" con modale di anteprima.
- Elenco clienti con ore, imponibile, badge fatturazione; tap → report con
  pulsanti PDF dettagliato/sintetico, Condividi (Web Share API Level 2 con
  `navigator.canShare({ files })`, altrimenti download), stato fatturazione.
- "Esporta Excel" del mese.
- Layout a due colonne su schermi larghi (uso da PC).

## Risks / Trade-offs

- Memoria su Cloud Run per i PDF: report piccoli, 512 MiB bastano; QuestPDF
  richiede le dipendenze native di SkiaSharp nell'immagine (non chiseled-extra):
  verificare il Dockerfile.
- Festività locali (santo patrono) non conteggiate: l'anomalia si ignora a mano.
