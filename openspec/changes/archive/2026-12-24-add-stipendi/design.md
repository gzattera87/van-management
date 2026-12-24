## Goals / Non-Goals

**Goals**: costo orario vicino alla realtà, con cinque minuti di lavoro al mese.

**Non-Goals**: calcolo di contributi, trattenute o TFR; archivio dei cedolini; accesso dei dipendenti ai propri compensi; file per la banca.

## Decisions

### D1. Modello
`CompensoMensile` (`IDiAzienda`)
| Colonna | Tipo | Note |
|---|---|---|
| Id, AziendaId, DipendenteId | int | FK composita |
| Anno, Mese | smallint | |
| Tipo | smallint | Ordinario 1, Tredicesima 2, Quattordicesima 3, Altro 4 |
| Netto | numeric(12,2) | da pagare al dipendente |
| Lordo | numeric(12,2) | NULL |
| CostoAzienda | numeric(12,2) | NULL finché il consulente non lo comunica |
| PagatoIl | date | NULL = da pagare |
| Note | varchar(500) | |
| audit, autore | | |

UNIQUE (DipendenteId, Anno, Mese, Tipo). CHECK: CostoAzienda ≥ Lordo ≥ Netto, quando presenti, con eccezione del tipo Altro.

### D2. Costo orario effettivo
```
costo effettivo = Σ CostoAzienda del periodo / (Σ minuti registrati nel periodo / 60)
```
Periodo: ultimi 12 mesi chiusi, o quelli disponibili se almeno 3, segnalato. Comprende le mensilità aggiuntive, quindi sui 12 mesi è corretto e su periodi brevi no:
l'app lo dice. I minuti comprendono le attività interne. Ferie e malattia entrano nel costo ma non nelle ore: è voluto, sono ore pagate e non lavorate.

Esempio: 34.800,00 € in 12 mesi e 1.740 ore = **20,00 €/h**.

"Usa questo costo" crea un `CostoDipendente` con la decorrenza scelta, proposta al primo giorno del mese aperto più vecchio. I mesi chiusi non cambiano.

### D3. Riservatezza
- Solo `/admin`. Nessun importo in notifiche, log, cruscotto dell'Ufficio o scadenzario.
- Nella previsione di cassa l'Amministratore vede una riga "Stipendi" con il totale; l'Ufficio riceve la previsione senza quella riga e senza indicazione che manchi.
- L'eliminazione è definitiva: sono dati personali senza documento collegato.

### D4. Endpoint
Sotto `/api/v1/aziende/{aziendaId}/admin`.

| Metodo | Path |
|---|---|
| GET | /stipendi?anno=&mese= (tutti i dipendenti, anche senza compenso) |
| PUT | /stipendi/{anno}/{mese} (salva la tabella del mese) |
| POST | /stipendi/paga `{ ids, data }` |
| GET | /dipendenti/{id}/costo-effettivo |
| GET | /scadenze/previsione (come Gestione, più il totale degli stipendi) |

## Risks / Trade-offs

- I backup contengono anche questi dati: il bucket R2 resta privato e l'accesso limitato a chi gestisce l'infrastruttura.
- Con pochi dipendenti un totale può rivelare il singolo stipendio: per questo non si mostra all'Ufficio nemmeno aggregato.
