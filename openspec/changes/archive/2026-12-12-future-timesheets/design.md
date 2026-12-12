# Design

## Context

Vedi proposal.md (Why). Stato attuale rilevato nel codice:

- **Backend**: `POST/PUT/DELETE /api/v1/aziende/{aziendaId}/assenze` e `/admin/assenze` (`Funzionalita/Assenze.cs`)
  non hanno alcun controllo sulla data futura: valgono solo `Dal`/`Al` (intervallo massimo `GiorniMassimi`),
  sovrapposizioni e `PeriodoMensile.MotivoBloccoAsync` sul mese di ogni giorno. Gli interventi invece rifiutano le
  date future in `ValidatoreIntervento` (`req.Data > Oggi` → 400 "Non puoi registrare lavori futuri") e nella copia
  di giornata (`req.AData > Oggi`).
- **Pianificazione**: `CaricamentoOccupazione` (`LavoriPianificati.cs`) legge le `Assenze` dell'intervallo
  richiesto, qualunque sia la data, e `CalcoloOccupazione` toglie i minuti di assenza dalla capienza;
  `SimulazionePianificazione` parte dalla stessa occupazione. Un'assenza futura registrata oggi è già considerata.
- **Frontend**:
  - `pagine/oggi/oggi.page.ts`: `futuro = data > oggiIso()`; il pulsante "giorno successivo" è disabilitato con
    `eOggi() || futuro()`, `sposta(-1)` da un giorno futuro salta a oggi, il "+" non è renderizzato nei giorni
    futuri (vi si arriva solo dal link di una notifica). Le card delle assenze si aprono in `ModaleAssenza` se il
    mese è modificabile, anche nel futuro.
  - `pagine/storico/storico.page.ts`: `meseCorrente()` disabilita "mese successivo"; le celle future sono
    `[disabled]` con opacità 0.4.
  - `pagine/oggi/modale-assenza.ts` supporta già la creazione (`dato` assente → titolo "Nuova assenza") e
    `modulo-assenza.ts` offre "Fino al" per i periodi di più giorni.
  - Il "+" nei giorni passati/oggi naviga a `/oggi/aggiungi` (`intervento.page.ts` con `data.schede = true`).

## Goals / Non-Goals

**Goals:**
- Navigazione e registrazione di assenze su qualunque giorno futuro, dalla scheda Oggi e dallo Storico.
- Fissare con test il comportamento già esistente del backend (assenze future accettate, effetto sulla capienza).

**Non-Goals:**
- Interventi futuri (restano vietati; il lavoro futuro si gestisce con i lavori pianificati).
- Nuove API, nuovi campi o migration: nessuna tabella è toccata.
- Assenze future nella coda offline: le assenze oggi non passano dalla coda e il change non lo cambia.
- Promemoria o notifiche legate alle assenze future.

## Decisions

### D1. Nessuna modifica al backend, solo test
Le assenze future sono già accettate e già lette dall'occupazione. Si aggiungono test xUnit (Testcontainers) che
lo fissano: creazione di un periodo futuro di ferie (mese successivo e data a +14 mesi), lettura con
`GET .../assenze?dal&al` futuri, effetto su `GET .../admin/lavori-pianificati/occupazione` e su
`POST .../admin/lavori-pianificati/simulazione`,
isolamento tra aziende e Operatore su assenza futura di un collega. Si verifica anche che lo stato di un mese
futuro senza `PeriodoMensile` risulti modificabile (`GET .../periodi/{anno}/{mese}`), perché la scheda Oggi decide
il "+" da lì.

*Alternativa scartata*: un limite massimo di orizzonte (es. 12 mesi) lato backend — l'utente ha scelto nessun
limite; resta il solo limite esistente sulla lunghezza dell'intervallo di una singola richiesta.

Endpoint coinvolti (invariati):

| Metodo | Path | Request | Response |
| --- | --- | --- | --- |
| GET | `/api/v1/aziende/{aziendaId}/assenze?dal&al` | — | `AssenzaDto[]` propri |
| POST | `/api/v1/aziende/{aziendaId}/assenze` | `AssenzaRequest { dal, al?, tipo, giornataIntera, minuti?, note? }` | 201 `AssenzaDto[]` |
| PUT/DELETE | `/api/v1/aziende/{aziendaId}/assenze/{id}` | `AssenzaRequest` / — | 200 `AssenzaDto` / 204 |
| POST/PUT/DELETE | `/api/v1/aziende/{aziendaId}/admin/assenze[/{id}]` | come sopra con `dipendenteId` | come sopra |

### D2. "+" in un giorno futuro: `ModaleAssenza` in creazione
Nel futuro il "+" apre `ModaleAssenza` con `data` = giornata mostrata e senza `dato`, come già si fa per la
modifica; alla chiusura con ruolo `salvato` si mostra `messaggioAssenzeSalvate` e si ricarica la giornata, che
resta quella futura. Nei giorni passati e oggi il "+" continua ad andare a `/oggi/aggiungi`.

*Alternativa scartata*: aprire `/oggi/aggiungi` con la sola scheda "Ferie o permessi". Richiederebbe nel modulo di
intervento un terzo stato (schede nascoste ma modulo assenza attivo), interferirebbe con la bozza automatica
dell'intervento e con la lettura della posizione; il modale esiste già e ha lo stesso modulo.

### D3. Navigazione libera nella scheda Oggi
- "giorno successivo" è sempre abilitato; `sposta(n)` sposta sempre di `n` giorni (non salta più a oggi).
- Resta "Torna a oggi" nei giorni futuri; nei giorni futuri restano nascosti totale ore, avviso giornata vuota,
  "Registra" (`registrabile()` già esclude il futuro) e le voci di copia del menu (già escluse).
- Il "+" nei giorni futuri segue `modificabile()` come oggi: mese in verifica/chiuso → "Mese chiuso alle modifiche".
- `?data=` futura continua a funzionare (link delle notifiche, Storico).

### D4. Storico sui mesi futuri
- Si rimuove il blocco di "mese successivo" (`meseCorrente`), senza limite.
- Le celle future non sono più `disabled`: il tocco apre `/oggi?data=…` come per i giorni passati. Mantengono uno
  stile attenuato (classe `futuro`) per distinguerle, ma le assenze future si colorano per tipo come le altre.
- `riepilogoMese` di un mese futuro restituisce giorni senza ore: totale 0 h, nessuna modifica al backend.

### D5. Interventi futuri: invariato e coperto da test
Il divieto resta in `ValidatoreIntervento` e nella copia; il campo data del modulo mantiene `[max]="oggi"`. Si
aggiunge un test API per "intervento in un giorno con ferie future" (400) a protezione della regola.

## Risks / Trade-offs

- [Assenze registrate per sbaglio molto avanti nel tempo] → restano visibili nello Storico e nella pianificazione
  (capienza ridotta) e si eliminano dalla scheda Oggi; nessun limite per scelta dell'utente.
- [Un giorno futuro in un mese poi messo in verifica/chiuso dall'Amministratore] → valgono le regole del mese già
  esistenti (409); l'app nasconde "+" e la modifica delle card.
- [Navigazione senza rete su giorni futuri] → proposte, assenze e agenda falliscono in silenzio come oggi; gli
  interventi del giorno futuro sono sempre vuoti. Nessun peggioramento.
- [Confusione tra "Oggi" e giorno futuro] → titolo con l'etichetta del giorno e "Torna a oggi" sempre visibile.

## Migration Plan

Solo frontend e test: deploy normale della PWA; nessuna migration, rollback ripubblicando la versione precedente.
