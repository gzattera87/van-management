# Design

## Context

Vedi proposal.md (Why) e la delta spec di `pianificazione-lavori` per i requisiti. Stato attuale rilevante:

- `pagine/pianificazione/pianificazione.page.ts` mostra solo una settimana (`lunedi` signal, frecce ±7
  giorni): griglia dipendenti × giorni sopra i 900 px (`perDipendente`), elenco per giorno sul telefono
  (`perGiorno`). Le funzioni pure stanno in `core/pianificazione.service.ts`.
- `GET .../admin/lavori-pianificati?dal&al&dipendenteId&clienteId` restituisce `LavoroPianificatoDto[]`
  con `MinutiPrevisti` (somma delle attività, null se nessuna ha durata) e, per assegnazione, il flag
  `Assente` (solo assenze a giornata intera). Intervallo massimo `InterventiEndpoints.GiorniMassimiElenco`
  = 62 giorni.
- `Azienda.OreGiornata` (decimal, 0 < x <= 24, default 8, modificabile in Impostazioni) è la "giornata
  convenzionale" del prospetto ore: quanto vale un'assenza a giornata intera. Resta invariata e non entra
  nell'occupazione. `Azienda.MinutiGiornata(ore)` converte ore decimali in minuti.
- `Dipendente` ha `RegistraOre`, `Attivo`, tariffe; `DipendenteRequest`/`DipendenteDto` in
  `Funzionalita/Dipendenti.cs`, modale in `pagine/anagrafiche/modali.ts`. Le ore di lavoro per dipendente
  non esistono ancora.
- Le righe della griglia sono i dipendenti attivi con `RegistraOre` più quelli che compaiono nei lavori.

## Goals / Non-Goals

**Goals:**
- Un solo punto di calcolo dell'occupazione (backend), coerente con il prospetto ore e le assenze.
- Vista mensile senza nuove dipendenze (niente librerie di calendario).

**Non-Goals:**
- Capienza diversa per giorno della settimana (es. sabato mezza giornata) o storicizzata: una sola cifra
  per dipendente, valida per tutte le date (anche passate).
- Prospetto ore: l'assenza a giornata intera continua a valere `Azienda.OreGiornata` anche per i
  part-time (decisione dell'utente, change più contenuto).
- Calendario dei giorni lavorativi/festivi: tutti i giorni hanno la stessa capienza (vedi D5 per la resa).
- Drag & drop dei lavori nella vista mensile, creazione di lavori dal mese (si fa dalla settimana).
- Occupazione nell'agenda dell'Operatore.

## Decisions

### D0. Ore di lavoro al giorno per dipendente

Nuova colonna su `Dipendenti`:

| Colonna | Tipo | Vincoli |
|---|---|---|
| OreGiornata | numeric(4,2) | NOT NULL DEFAULT 8, CHECK `CK_Dipendenti_OreGiornata` ("OreGiornata" > 0 AND "OreGiornata" <= 24) |

- Entità: `public decimal OreGiornata { get; set; } = 8m;` con commento "capienza giornaliera nella
  pianificazione". Stesso tipo e stesso vincolo di `Azienda.OreGiornata`.
- Migration `OreGiornataDipendenti`: `AddColumn` con `defaultValue: 8m` (i dipendenti esistenti
  prendono 8, come richiesto) e check; `Down` toglie check e colonna.
- API: `DipendenteRequest` riceve in coda `decimal OreGiornata = 8m` (facoltativo: client vecchi e
  importazione Excel restano compatibili); `DipendenteDto` aggiunge `decimal OreGiornata`. Validatore:
  `> 0` e `<= 24`, messaggio "Tra 0 e 24 ore" (come Impostazioni). Le ore restano solo nelle rotte
  `/admin/dipendenti`: agenda, proposte e altre risposte dell'Operatore non le espongono.
- Frontend: `ion-input` "Ore di lavoro al giorno" (decimal, step 0.5, min 0.5, max 24, default 8) nella
  modale del dipendente, visibile solo con RegistraOre (chi non registra ore non compare nella
  pianificazione); helper "Capienza giornaliera nella pianificazione".
- Alternativa scartata: colonna nullable con ripiego su `Azienda.OreGiornata`: due fonti per la stessa
  cifra e una regola in più da spiegare, senza vantaggi con un default fisso di 8.

### D1. Endpoint dedicato invece di calcolare sul client

`GET /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/occupazione?dal&al&dipendenteId`

| Parametro | Regola |
|---|---|
| `dal`, `al` | obbligatori come nell'elenco: default settimana corrente; `al < dal` → 400; più di 62 giorni → 400 |
| `dipendenteId` | facoltativo: restringe i dipendenti restituiti (un id di un'altra azienda → nessun dipendente, per il query filter) |

Nessun parametro `clienteId`: l'occupazione riguarda le persone, non il cliente (spec "Filtro cliente nel mese").

```
OccupazioneDto(List<GiornoOccupazioneDto> Giorni)
GiornoOccupazioneDto(DateOnly Data, int MinutiPianificati, int MinutiCapienza, bool Stima,
    List<OccupazioneDipendenteDto> Dipendenti)
OccupazioneDipendenteDto(int DipendenteId, int MinutiPianificati, int MinutiCapienza, bool Stima,
    bool AssenteGiornata, int MinutiAssenza, decimal OreGiornata)
```

Un elemento in `Giorni` per ogni data dell'intervallo (anche senza lavori); in `Dipendenti` tutti i
dipendenti considerati, in ordine di id. I totali del giorno sono la somma dei dipendenti.

Alternative scartate: (a) calcolare nel client dai `LavoroPianificatoDto`: mancano le ore dei dipendenti
e le assenze a ore, e il filtro cliente dell'elenco falserebbe il totale;
(b) aggiungere l'occupazione alla risposta dell'elenco: cambierebbe il tipo di risposta da array a
oggetto (**breaking** per il client attuale e i test).

Rotta registrata nello stesso gruppo `MapLavoriPianificati` (policy Amministratore già applicata dal
gruppo `/admin`); `/occupazione` non collide con `/{id:int}`.

### D2. Regole di calcolo (puro, in `Rapportini.Domain`)

`CalcoloOccupazione` (classe statica pura, testabile senza DB), per dipendente e giorno:

```
capienzaPiena   = Azienda.MinutiGiornata(Dipendente.OreGiornata)
minutiAssenza   = giornata intera ? capienzaPiena : Σ Minuti delle assenze a ore del giorno
capienza        = max(0, capienzaPiena − minutiAssenza)
conDurata       = Σ MinutiPrevisti dei lavori Pianificato con durata
conOraSenza     = 60 × numero di lavori con OraInizio e senza durata
giornataSenza   = numero di lavori senza OraInizio e senza durata
pianificati     = conDurata + conOraSenza
                  + (giornataSenza > 0 ? max(0, capienza − conDurata − conOraSenza) : 0)
stima           = conOraSenza > 0 || giornataSenza > 0
```

- L'assenza a giornata intera azzera la capienza del dipendente, qualunque siano le sue ore (non si usa
  `Assenza.MinutiEffettivi`, che vale l'`OreGiornata` dell'azienda ed è del prospetto ore).
- Un lavoro di giornata intera senza durate "riempie" la capienza residua una sola volta anche se sono
  più d'uno (due lavori di giornata intera senza durata sono già una giornata piena): evita valori
  arbitrari come 16/8 h.
- Eccezione: se la capienza residua è 0 (es. ferie a giornata intera), un lavoro di giornata intera senza
  durate vale `capienzaPiena`, così il conflitto "assente ma con un lavoro" risulta Oltre invece di
  sparire come 0/0 h. Caso coperto da un test.
- 60 minuti per il lavoro con ora senza durata: stessa convenzione del feed iCalendar (D5 di add-planner).
- Lavori `Annullato` esclusi; lavori `Svolto`/`NonSvolto` inclusi (la pianificazione resta quella).
- Dipendenti considerati: attivi con `RegistraOre`, più quelli assegnati a lavori `Pianificato`
  nell'intervallo (es. disattivati dopo l'assegnazione), con la stessa capienza.
- Squadra: somme semplici; `Stima` del giorno = OR dei dipendenti.

Query: tre letture `AsNoTracking` sull'intervallo (assegnazioni con lavoro e minuti previsti, assenze,
dipendenti) e aggregazione in memoria: al massimo 62 giorni × ~5 dipendenti.

### D3. Livelli dell'indicatore (frontend)

Funzione pura `livelloOccupazione(pianificati, capienza)` in `core/pianificazione.service.ts`:

| Livello | Condizione | Colore Ionic |
|---|---|---|
| `libera` | pianificati = 0 | `medium` (barra vuota) |
| `parziale` | 0 < pianificati < 90% capienza | `primary` |
| `piena` | 90% <= pianificati <= 100% | `success` |
| `oltre` | pianificati > capienza (anche capienza 0 con pianificati > 0) | `danger` |

Componente standalone `pagine/pianificazione/indicatore-occupazione.component.ts`
(`<app-occupazione [minuti] [capienza] [stima] [compatto]>`): barra orizzontale (larghezza = min(100%,
rapporto), con segno oltre il 100%), testo "5/8 h" con `durata`/`numeroIt` (mezz'ore come "7,5"),
asterisco e `title`/`aria-label` "Stima: alcuni lavori non hanno durata" se `stima`. Il testo rende il
livello leggibile senza colore (requisito di accessibilità della spec).

### D4. Vista settimanale

- La pagina carica in parallelo elenco e occupazione dello stesso intervallo (`Promise.all`, stessa
  protezione `ultima` dalle risposte superate). Un errore dell'occupazione non svuota i lavori: gli
  indicatori semplicemente non compaiono.
- Griglia: indicatore compatto in cima a ogni `td` (dipendente × giorno) e sotto l'etichetta del giorno
  nel `th` (squadra). Con il filtro dipendente l'intestazione mostra quello del dipendente.
- Telefono: nell'`ion-list-header` di ogni giorno l'indicatore della squadra; sotto, una riga di chip
  compatti "Luca 5/8" per i dipendenti con minuti pianificati > 0 o con assenza.

### D5. Vista mensile

- Signal `vista: 'settimana' | 'mese'` con `ion-segment` nella toolbar (sotto il titolo); valore salvato in
  `localStorage` con chiave `pianificazione.vista` (preferenza del dispositivo, non dell'azienda).
- Signal `meseCorrente` (`yyyy-MM-01`). Funzione pura `giorniMese(primo)` → da `lunediDi(primo)` fino alla
  domenica della settimana dell'ultimo giorno (35 o 42 giorni, sempre <= 62). Le frecce spostano di un mese,
  "Oggi" torna al mese corrente; il titolo è `etichettaMese(anno, mese)`.
- Riquadro del giorno: numero del giorno (attenuato se fuori mese, evidenziato se oggi), numero di lavori
  non annullati (rispettando filtri dipendente e cliente, dall'elenco già filtrato dal backend) e
  indicatore compatto: squadra, oppure del dipendente filtrato (`Dipendenti` dell'occupazione).
- Su telefono la griglia 7 colonne resta, con indicatore ridotto a barra + ore senza "h".
- Sabato e domenica senza lavori mostrano il riquadro senza indicatore, per non riempire il mese di
  "0/40 h"; con lavori l'indicatore compare normalmente. Stessa regola nella settimana.
- Tocco su un giorno → `vista = 'settimana'`, `lunedi = lunediDi(giorno)`, carica; sul telefono scroll
  all'intestazione di quel giorno (`id` sull'`ion-list-header`).
- Passando da settimana a mese si apre il mese del lunedì mostrato; da mese a settimana (segmento) la
  settimana che contiene il primo del mese, o quella di oggi se il mese è il corrente.

## Risks / Trade-offs

- [Ore del dipendente non storicizzate: cambiandole cambia anche la capienza dei giorni passati] → la
  pianificazione guarda soprattutto avanti; gli importi e il prospetto ore non ne dipendono.
- [Prospetto ore e pianificazione usano "giornate" diverse per un part-time (assenza a giornata intera =
  ore dell'azienda nel prospetto, capienza 0 nella pianificazione)] → scelta esplicita; un change futuro può
  allineare il prospetto alle ore del dipendente.
- [La stima per lavori senza durata può sovrastimare o sottostimare] → segnalata con asterisco e
  spiegazione; incentiva a inserire le durate previste.
- [Due chiamate per ogni cambio di settimana/mese] → payload piccoli (5 persone × max 42 giorni); nessuna
  cache necessaria, l'Amministratore usa la pagina online come oggi.
- [Griglia mensile stretta su telefoni piccoli] → indicatore compatto (solo barra + numero), dettaglio
  nella settimana con un tocco.

## Migration Plan

1. Migration EF Core `OreGiornataDipendenti` (colonna con default 8 e check, nessun altro backfill).
   Rollback: `Down` della migration, che toglie solo la colonna nuova.
2. Deploy backend prima del frontend: endpoint nuovo e campo della richiesta facoltativo, quindi il
   frontend vecchio continua a funzionare. Rollback del frontend indipendente.
