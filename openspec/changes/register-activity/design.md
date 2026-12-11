# Design

## Context

- Una voce della lista lavori (`LavoroDaFare`) arriva agli interventi solo attraverso i lavori
  pianificati: `LavoroPianificato.LavoroDaFareId` → `AssegnazioneLavoro` (una per assegnato) →
  `AssegnazioneLavoro.InterventoId`, valorizzato da `InterventiEndpoints.SalvaAsync` quando il
  dipendente registra con "Registra" (o conferma una proposta del lavoro di squadra) e azzerato quando
  l'intervento viene eliminato o spostato su un altro dipendente o cliente.
- Lo stato della voce oggi non si salva: `AvanzamentoLavori.CalcolaAsync` somma le durate previste ×
  assegnati dei lavori collegati non annullati e `AvanzamentoVoce.Stato` deriva DaPianificare / InParte /
  Pianificato, oppure Chiuso dal flag salvato `LavoroDaFare.Chiuso` (chiusura manuale).
- `v.Chiuso` è usato direttamente in tre punti: filtro della lista (`ListaLavori.cs`), validazione del
  collegamento di un lavoro a una voce (`LavoriPianificati.cs`, righe ~110 e ~216), simulazione e
  conferma (`SimulazionePianificazione.cs`, righe ~66 e ~167).
- La durata di un intervento è `Intervento.MinutiTotali` (somma delle righe di attività, calcolata dal
  backend). Gli enum sono serializzati come stringhe (`JsonStringEnumConverter`) e salvati come smallint.

## Goals / Non-Goals

**Goals:**
- Chiusura (e stato Parziale) derivata in lettura dalle ore registrate, coerente con l'avanzamento già
  derivato, in modo che eliminare o spostare un intervento la annulli senza codice di compensazione.
- Un'unica definizione di "voce chiusa" usata da lista, collegamento dei lavori e simulazione.

**Non-Goals:**
- Nessun cambiamento al salvataggio degli interventi, agli importi, all'agenda o al feed iCalendar.
- Gli interventi registrati senza partire da un lavoro collegato non vengono abbinati alla voce
  (nessun abbinamento per cliente o tipo di attività).
- Nessuna notifica all'Amministratore quando una voce si chiude.
- Nessuno storico della modalità: il cambio vale anche per le voci passate (vedi spec).

## Decisions

### D1. Dati

`Aziende`:

| Colonna | Tipo | Vincoli |
| --- | --- | --- |
| `ModalitaChiusuraLavori` | `smallint NOT NULL DEFAULT 1` | `CK_Aziende_ModalitaChiusuraLavori`: `IN (1, 2)` |

Enum C# `ModalitaChiusuraLavori : short { Totale = 1, Parziale = 2 }` in `Rapportini.Domain/Entita`
(accanto ad `Azienda`), mappato con `HasConversion<short>()` e default `Totale`. Il default in
database fa sì che le aziende esistenti siano in Totale senza script di dati.

`LavoriDaFare`:

| Colonna | Tipo | Vincoli |
| --- | --- | --- |
| `Riaperta` | `boolean NOT NULL DEFAULT false` | `CK_LavoriDaFare_ChiusoRiaperta`: `NOT ("Chiuso" AND "Riaperta")` |

`Chiuso`/`ChiusoIl` restano la chiusura manuale. `Riaperta = true` significa "riaperta a mano: ignora
la chiusura dalle ore registrate". Nessun nuovo indice: l'avanzamento passa già per l'indice
`(AziendaId, LavoroDaFareId)` dei lavori pianificati e per la PK degli interventi.

*Alternativa scartata*: sostituire `Chiuso` con un enum `ChiusuraManuale` (null / Chiusa / Riaperta).
Più pulito, ma tocca la migration dei dati e tutti gli usi di `Chiuso`; i due booleani con il check
esprimono gli stessi tre stati.

*Alternativa scartata*: salvare la chiusura automatica al salvataggio dell'intervento. Richiederebbe di
ricalcolarla anche su eliminazione, spostamento, cambio di stima e di modalità (decisione dell'utente:
stato ricalcolato).

### D2. Avanzamento e stato

`AvanzamentoLavori.CalcolaAsync` lavora per assegnazione invece che per lavoro:

- assegnazione **con** `InterventoId` (qualunque stato del lavoro) → `MinutiRegistrati += Intervento.MinutiTotali`;
- assegnazione **senza** intervento di un lavoro `Pianificato` → `MinutiPianificati += Σ AttivitaPrevista.Minuti`
  (`Stima = true` se il lavoro non ha durate);
- assegnazione senza intervento di un lavoro `Annullato` → nulla.

`AvanzamentoVoce(MinutiPianificati, MinutiRegistrati, Stima)` con, data `S = StimaMinuti`:

```
registratiUtili = min(MinutiRegistrati, S)
residui         = max(0, S − MinutiPianificati − registratiUtili)
oltre           = max(0, MinutiPianificati + MinutiRegistrati − S)
chiusaDaOre     = !Riaperta && (modalita == Totale ? MinutiRegistrati > 0 : MinutiRegistrati >= S)
stato = Chiuso         se Chiuso || chiusaDaOre
        Parziale       se modalita == Parziale && MinutiRegistrati > 0
        Pianificato    se residui == 0
        DaPianificare  se MinutiPianificati == 0 && MinutiRegistrati == 0
        InParte        altrimenti
```

`StatoLavoroDaFare` aggiunge `Parziale` in coda. La modalità si legge una volta per richiesta da
`Aziende` (come già il passo di arrotondamento).

### D3. Condizione "voce chiusa" condivisa

Per i filtri in SQL serve la stessa regola come espressione traducibile da EF Core. In
`ListaLavori.cs` una funzione statica

```csharp
static Expression<Func<LavoroDaFare, bool>> Chiusa(IQueryable<AssegnazioneLavoro> assegnazioni,
    IQueryable<Intervento> interventi, ModalitaChiusuraLavori modalita)
```

costruisce `v.Chiuso || (!v.Riaperta && <minuti registrati della voce> {> 0 | >= v.StimaMinuti})`, con i
minuti registrati come subquery correlata su assegnazioni → lavoro (`LavoroDaFareId == v.Id`) →
intervento. È usata da:

- `GET /admin/lista-lavori?stato=aperte|parziali|chiuse|tutte` (`parziali` = non chiusa, modalità
  Parziale e minuti registrati > 0; altrimenti 400 come oggi);
- `LavoriPianificati.cs`: "La voce è chiusa" per un lavoro nuovo o non ancora collegato e il controllo
  del duplica;
- `SimulazionePianificazione.cs`: caricamento delle voci aperte e rivalidazione alla conferma (già sotto
  blocco `FOR UPDATE` delle voci).

Il residuo usato dalla simulazione è `AvanzamentoVoce.Residui`, quindi le voci Parziali entrano con le
sole ore mancanti senza altre modifiche all'algoritmo puro.

### D4. Endpoint

| Metodo e path | Request | Response |
| --- | --- | --- |
| `GET /api/v1/aziende/{aziendaId}/admin/impostazioni` | — | `ImpostazioniDto` + `modalitaChiusuraLavori: "Totale" \| "Parziale"` |
| `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni` | `ImpostazioniDto` con `modalitaChiusuraLavori?` (null o assente = invariata; valore non ammesso → 400) | `ImpostazioniDto` |
| `GET /api/v1/aziende/{aziendaId}/admin/lista-lavori?stato=aperte\|parziali\|chiuse\|tutte&clienteId&dipendenteId` | — | `LavoroDaFareDto[]` |
| `GET /api/v1/aziende/{aziendaId}/admin/lista-lavori/{id}` | — | `LavoroDaFareDto` |
| `POST /api/v1/aziende/{aziendaId}/admin/lista-lavori/{id}/chiudi` | — | `LavoroDaFareDto`; imposta `Chiuso = true`, `Riaperta = false` |
| `POST /api/v1/aziende/{aziendaId}/admin/lista-lavori/{id}/riapri` | — | `LavoroDaFareDto`; imposta `Chiuso = false` e `Riaperta = true` solo se in quel momento la voce sarebbe chiusa dalle ore registrate, altrimenti `Riaperta` invariato |

`LavoroDaFareDto` aggiunge in coda `MinutiRegistrati int`, `ChiusuraAutomatica bool` (stato Chiuso per
le ore registrate e non a mano) e `Riaperta bool`. `ImpostazioniDto` aggiunge in coda
`ModalitaChiusuraLavori? ModalitaChiusuraLavori = null`, validato con `IsInEnum()`. Nessun campo di
importo; `GET /cataloghi` non cambia.

Riapertura: impostare `Riaperta = true` anche su una voce chiusa a mano senza ore registrate non
cambierebbe lo stato ma la renderebbe immune a chiusure future; per questo `riapri` lo imposta solo
quando la chiusura dalle ore è attiva. Lo stato calcolato dopo `riapri` segue D2.

### D5. Frontend

- `pagine/impostazioni/impostazioni.page.ts`: sezione "Lista lavori" con `ion-radio-group`
  "Chiusura delle voci dagli interventi" — Totale ("Basta un'ora registrata per chiudere la voce") /
  Parziale ("La voce si chiude quando le ore registrate raggiungono la stima; prima è Parziale").
- `pagine/pianificazione/lista-lavori.component.ts`: badge `Parziale` (colore `tertiary`), testo
  "Chiusa · ore registrate" quando `chiusuraAutomatica`, avanzamento "registrate + pianificate / stima"
  con barra a due segmenti, filtro stato con "Parziali".
- `lavoro-da-fare.modal.ts`: "Chiudi" disponibile anche per le voci Parziali; "Riapri" per le voci
  chiuse dalle ore registrate con il testo "Resterà aperta finché non la chiudi tu".
- `core/modelli.ts`: `StatoLavoroDaFare` con `'Parziale'`, campi nuovi di `LavoroDaFare` e
  `Impostazioni`.

## Risks / Trade-offs

- [Subquery correlata nei filtri e nella simulazione] → poche decine di voci per azienda; la subquery
  passa per indici esistenti. Se servisse, si può materializzare l'avanzamento in memoria come già fa
  `DtoAsync`.
- [Registrazione di un intervento durante la conferma della simulazione] → la conferma blocca le voci
  ma non le assegnazioni: un intervento salvato nello stesso istante può far confermare un lavoro su
  una voce appena chiusa. Effetto limitato (un lavoro in più, modificabile o annullabile); si accetta
  invece di bloccare le voci nel salvataggio degli interventi, che è il percorso più frequente e offline.
- [Cambio di modalità retroattivo] → passare a Totale chiude in un colpo tutte le voci con almeno
  un'ora registrata. Il testo della scelta nelle impostazioni lo dice esplicitamente e l'effetto si
  annulla tornando a Parziale; un conteggio in anteprima delle voci coinvolte resta fuori da questo change.
- [Assegnazione svolta che non conta più come prevista] → le ore pianificate di una voce possono
  scendere quando un dipendente registra meno del previsto; è voluto (contano le ore reali) e i
  residui restano corretti.

## Migration Plan

1. Migration EF Core `AddChiusuraLavoriDaInterventi`: aggiunge `Aziende.ModalitaChiusuraLavori`
   (default 1) e `LavoriDaFare.Riaperta` (default false) con i check. Nessun aggiornamento di dati.
2. Deploy dell'API prima della PWA: i nuovi campi sono facoltativi e in coda, il client vecchio
   continua a funzionare (vede le voci chiuse dalle ore come chiuse; `Parziale` non compare in
   modalità Totale, che è il default).
3. Rollback: la migration `Down` elimina le due colonne; nessun dato perso oltre alla modalità scelta
   e ai flag di riapertura.
