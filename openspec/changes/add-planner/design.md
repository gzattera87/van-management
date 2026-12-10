# Design

## Context

Vedi proposal.md per le motivazioni. Stato attuale rilevante:

- `Intervento` è il lavoro già svolto; `PropostaIntervento` è il precedente più vicino a questo change
  (tabella con `AziendaId`, FK composite verso intervento e dipendente, FK semplice `ON DELETE SET NULL`
  verso l'intervento creato) e ne riusiamo lo schema.
- `InterventiEndpoints.SalvaAsync` concentra validazione, calcolo importi e controllo dello stato del mese;
  `InterventoRequest` ha già campi facoltativi in coda (`ColleghiIds`, `ChiaveClient`).
- `ServizioNotifiche` invia push FCM a tutti i dispositivi di un utente ed è "best effort" (un errore non fa
  fallire l'operazione); `NotificheProposte` e `TestiNotifiche` (titolo con ragione sociale se l'utente è in
  più aziende, `LinkOggi`) sono il modello per le nuove notifiche.
- Le esecuzioni senza azienda corrente (Cloud Scheduler) leggono con `IgnoreQueryFilters()` e filtri espliciti;
  `ContestoRichiesta.ImpostaAzienda` permette di impostare l'azienda a mano.
- `Azienda.FusoOrario` (IANA, default Europe/Rome) e `Azienda.ArrotondamentoMinuti` esistono già.
- `IndirizziClienti` ha già la chiave alternativa `(AziendaId, ClienteId, Id)`, usata dagli interventi per
  garantire che l'indirizzo sia del cliente.
- `IVerificaUtilizzo` / `VerificaUtilizzoInterventi` decide se un'anagrafica si cancella o si disattiva.
- Il frontend ha la cache offline per azienda (`db-locale.service`), la coda degli interventi
  (`coda.service`), il modulo di intervento con bozza e un helper di download file (`core/file.ts`).

## Goals / Non-Goals

**Goals:**
- Pianificazione multi-dipendente con stato per dipendente ricavato dal collegamento all'intervento.
- Calendario sul telefono senza servizi esterni nuovi, senza OAuth e senza costi.
- Nessun impatto sul calcolo degli importi: il lavoro pianificato non ha prezzi.

**Non-Goals:**
- Lavori ricorrenti (es. "ogni martedì da Rossi"): per ora c'è "Duplica"; la ricorrenza è un change a sé.
- Mezzo e attrezzature previsti nel lavoro.
- Inviti email con accettazione/rifiuto (`METHOD:REQUEST`) e scrittura diretta in Google Calendar.
- Promemoria push programmato prima del lavoro: l'avviso lo dà il calendario (`VALARM`).
- Ottimizzazione dei percorsi o della distribuzione dei lavori.

## Decisions

### D1. Modello dati: lavoro + assegnazioni + attività previste

Un lavoro di squadra è un solo record con N assegnazioni; lo stato "svolto" è per assegnazione, perché ogni
dipendente registra il proprio intervento (coerente con il lavoro di squadra esistente). Alternativa scartata:
un lavoro per dipendente: complica modifica, spostamento e annullamento della squadra.

**`LavoriPianificati`** (`LavoroPianificato : IDiAzienda, IConAudit`)

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int | PK, IDENTITY |
| AziendaId | int | NOT NULL, FK → Aziende RESTRICT; AK (AziendaId, Id) |
| Data | date | NOT NULL |
| OraInizio | time | NULL = giornata intera |
| ClienteId | int | NOT NULL, FK (AziendaId, ClienteId) → Clienti(AziendaId, Id) RESTRICT |
| IndirizzoClienteId | int | NOT NULL, FK (AziendaId, ClienteId, IndirizzoClienteId) → IndirizziClienti(AziendaId, ClienteId, Id) RESTRICT |
| Note | varchar(1000) | NULL |
| Stato | smallint | NOT NULL, enum `StatoLavoroPianificato` { Pianificato = 1, Annullato = 2 } |
| Sequenza | int | NOT NULL DEFAULT 0, CHECK >= 0 — `SEQUENCE` iCalendar |
| CreatoDaId, ModificatoDaId | int | NOT NULL, FK → Dipendenti RESTRICT |
| CreatoIl, ModificatoIl | timestamptz | NOT NULL |

Indici: (AziendaId, Data); (AziendaId, ClienteId).

**`LavoriPianificatiDipendenti`** (`AssegnazioneLavoro : IDiAzienda, IConAudit`): ha `AziendaId` (come
`ProposteInterventi`) perché si interroga direttamente per dipendente (agenda, feed) e serve la FK composita.

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int | PK, IDENTITY |
| AziendaId | int | NOT NULL, FK → Aziende RESTRICT |
| LavoroPianificatoId | int | NOT NULL, FK (AziendaId, LavoroPianificatoId) → LavoriPianificati(AziendaId, Id) CASCADE |
| DipendenteId | int | NOT NULL, FK (AziendaId, DipendenteId) → Dipendenti(AziendaId, Id) RESTRICT |
| InterventoId | int | NULL, FK semplice → Interventi(Id) ON DELETE SET NULL |
| CreatoIl, ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (LavoroPianificatoId, DipendenteId); (AziendaId, DipendenteId); UNIQUE (InterventoId)
WHERE InterventoId IS NOT NULL (un intervento soddisfa al più un'assegnazione).

**`LavoriPianificatiAttivita`** (`AttivitaPrevista : IConAudit`, riga figlia senza AziendaId)

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int | PK, IDENTITY |
| LavoroPianificatoId | int | NOT NULL, FK → LavoriPianificati CASCADE |
| TipoAttivitaId | int | NOT NULL, FK → TipiAttivita RESTRICT (azienda garantita dal validatore) |
| Minuti | int | NULL, CHECK (Minuti IS NULL OR Minuti > 0) |
| Descrizione | varchar(200) | NULL |
| Ordine | smallint | NOT NULL |
| CreatoIl, ModificatoIl | timestamptz | NOT NULL |

**`Dipendenti.TokenCalendario`** varchar(64) NULL, UNIQUE WHERE NOT NULL.

### D2. Stato per dipendente calcolato, non salvato

`StatoAssegnazione` (solo DTO): `Svolto` se `InterventoId` non è null; altrimenti `NonSvolto` se
`Data < oggi` nel fuso dell'azienda; altrimenti `DaFare`. Più il flag `Assente` se esiste un'`Assenza` a
giornata intera del dipendente in quella data. Salvarlo richiederebbe un job notturno per il passaggio a
"non svolto": calcolarlo in lettura è banale e sempre corretto.

### D3. Collegamento intervento ↔ lavoro

`InterventoRequest` riceve in coda `int? LavoroPianificatoId = null`. Solo in **creazione** (POST operatore e
admin), dentro la stessa transazione di `SalvaAsync`:
1. cerca l'assegnazione (LavoroPianificatoId, DipendenteId dell'intervento) su un lavoro `Pianificato` → se
   assente 400 ("Lavoro non assegnato a questo dipendente");
2. se `InterventoId` è già valorizzato → 409 ("Lavoro già registrato");
3. imposta `InterventoId` al nuovo intervento.

In PUT il campo è ignorato: il collegamento nasce alla creazione. La data dell'intervento può differire da
quella del lavoro (lavoro finito il giorno dopo); restano valide le regole esistenti (niente date future,
stato del mese). Con `ChiaveClient` ripetuta si restituisce l'intervento esistente senza ricontrollare.
Eliminando l'intervento, la FK `SET NULL` riporta l'assegnazione a Da fare / Non svolto.

### D4. Feed iCalendar anonimo con token segreto

I calendari (Google, Apple, Outlook) scaricano un URL senza header di autenticazione: serve un segreto
nell'URL. Il token è di 32 byte da `RandomNumberGenerator`, codificato base64url (43 caratteri), creato alla
prima `GET /calendario` e sostituito da "Rigenera". Si salva in chiaro: il profilo deve poter mostrare e
copiare il link in ogni momento, e chi legge il DB vede comunque già tutti i dati che il feed espone.
Alternative scartate: hash del token (il link non sarebbe più rivisualizzabile); JWT firmato con scadenza
(i calendari iscritti non rinnovano l'URL, e un JWT non si revoca senza una blacklist).

`GET /calendario/{token}.ics` è mappato fuori da `/api/v1` con `AllowAnonymous`: nuova eccezione esplicita
alla regola delle rotte sotto `/aziende/{aziendaId}`. Lookup `Dipendenti.IgnoreQueryFilters()` per token,
`Attivo` e azienda `Attiva` (altrimenti 404 identico al token inesistente), poi
`ContestoRichiesta.ImpostaAzienda(...)` per leggere con i filtri normali. Header:
`Content-Type: text/calendar; charset=utf-8`, `Cache-Control: private, max-age=900`. Finestra: da
oggi − 30 a oggi + 90 giorni, solo lavori `Pianificato`.

L'URL pubblico si compone da `Calendario:UrlBase` (configurazione, l'URL di Cloud Run) con fallback su
scheme/host della richiesta; `webcalUrl` = stesso URL con schema `webcal://`; `googleUrl` =
`https://calendar.google.com/calendar/r?cid=<webcalUrl url-encoded>` (Google Calendar su Android non apre
`webcal://`).

### D5. Generatore iCalendar interno

`Rapportini.Domain/Calendario/ScrittoreICalendar` (puro, testabile senza DB): ~100 righe per VCALENDAR/VEVENT/
VALARM, escaping RFC 5545 (`\\`, `\;`, `\,`, `\n`), folding a 75 ottetti UTF-8, CRLF. Alternativa scartata:
Ical.Net, una dipendenza per poche proprietà fisse.

Contenuto (stesso per feed e file singolo):
- Calendario: `VERSION:2.0`, `PRODID:-//Rapportini//Pianificazione//IT`, `CALSCALE:GREGORIAN`,
  `METHOD:PUBLISH`, `X-WR-CALNAME:Lavori · <RagioneSociale>`, `X-WR-TIMEZONE:<FusoOrario>`,
  `REFRESH-INTERVAL;VALUE=DURATION:PT1H`, `X-PUBLISHED-TTL:PT1H`.
- Evento: `UID:lavoro-<Id>@rapportini` (stabile; lo stesso per tutti gli assegnati, ognuno nel proprio
  calendario), `SEQUENCE:<Sequenza>`, `DTSTAMP:<ModificatoIl UTC>`, `SUMMARY:<Cliente> · <Etichetta>`,
  `LOCATION:<IndirizzoCompleto>`, `DESCRIPTION:` attività ("Potatura siepi 3 h"), note, "Con: Marco, Ahmed",
  `URL:` link all'agenda nell'app.
- Con ora: `DTSTART`/`DTEND` in UTC (convertiti dal fuso dell'azienda, così non serve un blocco VTIMEZONE);
  durata = somma dei minuti previsti, 60 se nessuno; `VALARM` `TRIGGER:-PT30M`.
- Giornata intera: `DTSTART;VALUE=DATE` e `DTEND;VALUE=DATE` = giorno dopo; `VALARM` `TRIGGER:-PT6H`
  (18:00 del giorno prima).
- `Sequenza` si incrementa a ogni modifica salvata del lavoro.

### D6. Notifiche push

`NotificheLavori` sul modello di `NotificheProposte`, chiamato dopo il commit. Il servizio dei lavori calcola
la differenza tra prima e dopo:

| Evento | Destinatari | Testo |
|---|---|---|
| creazione, duplica, dipendente aggiunto | nuovi assegnati | "Nuovo lavoro: {Cliente} · {ggg dd/MM} {HH:mm}" |
| cambio di Data, OraInizio o IndirizzoClienteId | assegnati non svolti rimasti | "Lavoro spostato: {Cliente} · {ggg dd/MM} {HH:mm}" |
| annullamento, dipendente tolto | interessati non svolti | "Lavoro annullato: {Cliente} · {ggg dd/MM}" |

Solo se la data (nuova, o vecchia per l'annullamento) è >= oggi nel fuso dell'azienda; solo dipendenti attivi
con `UtenteId`. Indipendente da `PromemoriaAttivi`, che riguarda solo il promemoria giornaliero (come le
notifiche di proposta). Link: `TestiNotifiche.LinkOggi(aziendaId, data)`.

### D7. Endpoint

Amministratore — `/api/v1/aziende/{aziendaId}/admin/lavori-pianificati`:

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/?dal&al&dipendenteId&clienteId` | default settimana corrente; intervallo max 62 giorni (altrimenti 400) | 200 `LavoroPianificatoDto[]` |
| GET | `/{id}` | — | 200 `LavoroPianificatoDto` / 404 |
| POST | `/` | `LavoroPianificatoRequest` | 201 `LavoroPianificatoDto` / 400 |
| PUT | `/{id}` | `LavoroPianificatoRequest` | 200 / 400 / 404 / 409 (annullato, tolto un dipendente che l'ha svolto) |
| POST | `/{id}/duplica` | `{ data }` | 201 `LavoroPianificatoDto` |
| POST | `/{id}/annulla` | — | 200 `LavoroPianificatoDto` |
| DELETE | `/{id}` | — | 204 / 409 (interventi collegati) |

E `DELETE /api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/calendario` → 204 (revoca il token).

```
LavoroPianificatoRequest(DateOnly Data, TimeOnly? OraInizio, int ClienteId, int IndirizzoClienteId,
    List<int> DipendentiIds, List<AttivitaPrevistaRequest>? Attivita, string? Note)
AttivitaPrevistaRequest(int TipoAttivitaId, int? Minuti, string? Descrizione)

LavoroPianificatoDto(int Id, DateOnly Data, TimeOnly? OraInizio, int ClienteId, string ClienteNome,
    int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta, string? Note, string Stato,
    int? MinutiPrevisti, List<AttivitaPrevistaDto> Attivita, List<AssegnazioneDto> Dipendenti)
AttivitaPrevistaDto(int TipoAttivitaId, string Nome, int? Minuti, string? Descrizione)
AssegnazioneDto(int DipendenteId, string Nome, string Cognome, string Stato /* DaFare|Svolto|NonSvolto */,
    bool Assente, int? InterventoId)
```

Validazione (FluentValidation): almeno un dipendente, senza duplicati, attivi e con `RegistraOre`; cliente,
indirizzo del cliente e tipi attività attivi dell'azienda corrente; `Minuti` multiplo di
`ArrotondamentoMinuti` e somma <= 24 h; `Note` <= 1000.

Dipendente — `/api/v1/aziende/{aziendaId}`:

| Metodo | Path | Response |
|---|---|---|
| GET | `/agenda?dal&al` (default oggi..oggi+14, max 62 giorni) | 200 `AgendaVoceDto[]` solo con le proprie assegnazioni su lavori Pianificato |
| GET | `/agenda/{lavoroId}/ics` | 200 `text/calendar`, `Content-Disposition: attachment; filename="lavoro-{id}.ics"` / 404 |
| GET | `/calendario` | 200 `{ url, webcalUrl, googleUrl }` (crea il token se manca) |
| POST | `/calendario/rigenera` | 200 `{ url, webcalUrl, googleUrl }` |

```
AgendaVoceDto(int LavoroId, DateOnly Data, TimeOnly? OraInizio, int ClienteId, string ClienteNome,
    int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta, string IndirizzoCompleto,
    List<AttivitaPrevistaDto> Attivita, string? Note, List<string> Colleghi, string Stato, int? InterventoId)
```

Nessun DTO contiene tariffe, costi o importi. Per `/calendario` un dipendente con `RegistraOre = false`
riceve 404 (non ha lavori).

Pubblico: `GET /calendario/{token}.ics` → 200 `text/calendar` / 404.

### D8. Frontend

- `pagine/pianificazione/pianificazione.page.ts` (rotta `pianificazione`, `soloAmministratore`): selettore
  settimana; su schermo largo griglia dipendenti × giorni, su telefono elenco per giorno con chip dei
  dipendenti colorati per stato. Modale `lavoro-pianificato.modal` che riusa il selettore cliente/indirizzo
  e le scelte rapide di attività e durate del modulo di intervento; azioni Duplica, Annulla, Elimina.
- Scheda Oggi: sezione "Lavori pianificati" per la data mostrata (pulsanti "Registra" e "Aggiungi al
  calendario"), sezione "Prossimi lavori" solo per oggi. `agenda.service` con cache per azienda in
  `db-locale` (stessa politica di freschezza degli interventi).
- "Registra" → `oggi/nuovo?lavoro={id}`: il modulo precompila dai dati dell'agenda (anche offline) e invia
  `lavoroPianificatoId`; la coda offline lo conserva nella richiesta.
- Menu/profilo: "Collega al calendario" con "Iscriviti" (webcal, iPhone/Outlook), "Google Calendar"
  (`googleUrl`), "Copia link", "Rigenera link" con conferma, e due righe di istruzioni.
- Shell: scheda "Pianificazione" per l'Amministratore (anche con RegistraOre = false).

## Risks / Trade-offs

- [Google Calendar aggiorna i calendari iscritti ogni 8–24 ore e ignora `REFRESH-INTERVAL`] → le push di
  assegnazione/spostamento/annullamento arrivano subito; il testo in "Collega al calendario" lo dice.
- [Google Calendar e iOS ("Rimuovi avvisi") possono ignorare i `VALARM` dei calendari iscritti] → l'utente
  può impostare le notifiche predefinite del calendario iscritto; lo spieghiamo nelle istruzioni.
- [Un evento aggiunto con il file `.ics` non si aggiorna se il lavoro cambia] → il feed è la via consigliata;
  la push "Lavoro spostato/annullato" avvisa comunque.
- [Il link del feed è un segreto al portatore: inoltrato, mostra clienti e indirizzi] → nessun prezzo nel
  feed, rigenerazione dal profilo, revoca dall'Amministratore, 404 per dipendenti disattivati.
- [Cold start di Cloud Run (min-instances 0) sulle richieste dei calendari] → i client calendario tollerano
  risposte lente; `Cache-Control` di 15 minuti limita le chiamate. Con 5 dipendenti il traffico è trascurabile.
- [Una scheda in più nella tab bar dell'Amministratore] → etichette corte; se serve, Impostazioni passa nel
  menu in un change successivo.

## Migration Plan

1. Migration EF Core `AddPianificazione`: tre tabelle nuove e la colonna `Dipendenti.TokenCalendario`,
   nessun backfill. Rollback: `Down` della migration (elimina tabelle e colonna; nessun dato esistente toccato).
2. Configurazione `Calendario__UrlBase` sul servizio Cloud Run (workflow di deploy e `docs/`).
3. Deploy backend prima del frontend: il campo `lavoroPianificatoId` è facoltativo, quindi il vecchio
   frontend resta compatibile.
