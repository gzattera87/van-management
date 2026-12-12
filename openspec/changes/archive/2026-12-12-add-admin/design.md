# Design

## Context

Lo stato attuale e i vincoli che contano per questa modifica:

- **Backend**: c'è già tutto il necessario per *scrivere* per conto di altri.
  - `POST/PUT/DELETE admin/interventi` accettano `dipendenteId` e usano lo stesso `SalvaAsync` dell'Operatore
    (validazione, mese, date future, 16 ore, lavoro pianificato collegato).
  - `GET/POST/PUT/DELETE admin/assenze` fanno lo stesso per le assenze; `GET admin/assenze` filtra già per
    `dal`, `al` e `dipendenteId`.
- **Letture mancanti**: mancano le *letture per giornata*. `GET admin/interventi` lavora per anno/mese, con
  paginazione. `GET agenda` restituisce solo i lavori di `ctx.DipendenteId`.
- **Frontend**: `OggiPage` legge solo i propri dati (`InterventiService`, `AssenzeService`, `AgendaService`,
  `ProposteService`, `CodaService`). `Intervento` ha una modalità `admin` legata alla rotta
  `/mese/intervento/:id`: legge e salva con `AdminInterventiService` e nasconde i colleghi presenti.
- **Persone selezionabili**: `AnagraficheService.dipendenti()` (admin) dà l'elenco dei dipendenti.
- **Ruolo**: `AziendaCorrenteService` espone `amministratore()`, `registraOre()` e il proprio `dipendenteId`.

## Goals / Non-Goals

**Goals:**
- Una sola pagina Oggi con due "sorgenti" di dati: personale (comportamento attuale, intatto) e "per conto di"
  (API admin), scelta in base alla persona del filtro.
- Nessun cambiamento alle API esistenti né al comportamento dell'Operatore.

**Non-Goals:**
- Lo Storico per un'altra persona: resta personale. L'Amministratore ha già Gestione → Mese.
- I suggerimenti del modulo per la persona scelta: indirizzi recenti, "Come l'ultima volta" e ultimo mezzo
  restano quelli dell'utente collegato.
- La coda offline per conto di altri.
- La copia di giornata per conto di altri.
- Le proposte ai colleghi create dall'Amministratore per un altro.
- Gli importi nelle card della scheda Oggi: le card restano come oggi, anche se la risposta admin li contiene.
- La scheda Oggi per l'Amministratore con RegistraOre = false: resta assente (decisione dell'utente).

## Decisions

### 1. Persona nell'URL: `?dipendente=<id>`

La persona del filtro vive nel query param `dipendente`, accanto a `data`. Se il param manca, o è uguale al
proprio `dipendenteId`, la pagina è in modalità personale.

- `vaiA()` conserva il param.
- Il modulo lo riceve e, dopo il salvataggio, torna su `/oggi?data=…&dipendente=…` con la persona del salvataggio.
- Per l'Operatore il param si ignora.

*Alternativa*: un signal in un service globale. Scartata perché non sopravvive al reload e complica il ritorno
dal modulo. L'URL segue lo schema già usato per `data`.

### 2. Endpoint di lettura nuovi, nell'area admin

Si aggiungono due endpoint invece di parametrizzare quelli personali con `dipendenteId`. Così le rotte non-admin
restano "solo i miei dati" per costruzione e la policy "Amministratore" del gruppo `/admin` dà già il 403.

| Metodo | Path | Query | Response |
|---|---|---|---|
| GET | `/api/v1/aziende/{aziendaId}/admin/interventi/giornata` | `dipendenteId` (int, obbligatorio), `data` (date, obbligatoria) | `200 InterventoAdminDto[]`, ordinati per Id |
| GET | `/api/v1/aziende/{aziendaId}/admin/agenda` | `dipendenteId` (int, obbligatorio), `dal`, `al` (date, default oggi; massimo `GiorniMassimiElenco` giorni) | `200 AgendaVoceDto[]` |

Regole comuni ai due endpoint:

- `dipendenteId` si cerca con il query filter dell'azienda. Se non lo trova risponde `400` ProblemDetails sul
  campo `dipendenteId` ("Dipendente non trovato"): lo stesso esito di un dipendente di un'altra azienda.
- `giornata` calcola gli `Avvisi` come l'elenco personale: totale minuti della giornata del dipendente e
  presenza di un'assenza (`GiornateAssenzaAsync`).
- `agenda` riusa `LavoriDi(db, dipendenteId)`, `Ordinati` e `Voce(l, dipendenteId, oggi)` di
  `CalendarioDipendente.cs`. Si registra in `Program.cs` come `admin.MapGroup("/agenda").MapAgendaAdmin()`.

*Alternativa*: estendere `GET admin/interventi` con `dal`/`al`. Scartata: quell'endpoint ha anno/mese
obbligatori, paginazione e filtro anomalie. Mischiare i due usi rende ambigua la validazione.

Le scritture riusano gli endpoint admin esistenti, senza modifiche:

- `POST admin/interventi` con `dipendenteId`, `PUT` e `DELETE admin/interventi/{id}`.
- `POST admin/assenze` con `dipendenteId`, `PUT` e `DELETE admin/assenze/{id}`.

In `PUT` il client non invia `dipendenteId`, così la persona non cambia. Nessuna tabella, colonna o indice
cambia; nessuna formula di importo cambia (il calcolo resta in `SalvaAsync`).

### 3. Sorgente dati di `OggiPage`

Si aggiunge `persona = computed(...)`: `null` in modalità personale, l'id altrimenti. Con `persona` valorizzata:

- **interventi**: `AdminInterventiService.giornata(dipendenteId, data)`. Il DTO admin si mappa sul modello
  `Intervento` usato dalle card, scartando gli importi.
- **assenze**: `AdminAssenzeService.elenco(data, data, dipendenteId)`: service nuovo (oggi non esiste nel frontend) sopra gli endpoint `admin/assenze` esistenti.
- **lavori pianificati e prossimi**: `AgendaService.elencoDi(dipendenteId, dal, al)`. Solo online: niente cache
  locale per conto di altri.
- **proposte e coda**: non si caricano, si azzerano.
- **menu copia**: non si offre.
- **stato del mese**: invariato. Dipende dal ruolo dell'utente collegato, che è Amministratore.

Il filtro è un `ion-select` sotto la toolbar, visibile solo se `azienda.amministratore()`.

- Le opzioni sono il proprio dipendente più i dipendenti `attivo && registraOre` di `AnagraficheService.dipendenti()`.
- Si caricano una volta per azienda.
- Un id nell'URL che non è tra le opzioni riporta alla modalità personale.

### 4. Modulo di intervento: modalità "per conto di"

Oggi `admin()` è legato alla rotta. Si introduce `perConto = signal<number | null>`: il dipendente scelto,
quando è diverso da sé.

- **Lettura e salvataggio**: con `perConto` si usa `AdminInterventiService`.
  - `leggi` di un id aperto da `/oggi/:id?dipendente=X`.
  - `crea` con `dipendenteId`.
  - `modifica` senza `dipendenteId`.
- **Colleghi presenti**: con `perConto` si nascondono e `colleghiIds` non si invia, come in `admin()`.
- **Campo "Persona"**: un `ion-select` in testa al modulo, solo per l'Amministratore e solo in creazione
  (`/oggi/aggiungi`, `/oggi/nuovo` con `?lavoro`).
  - È preimpostato dal param `dipendente`, altrimenti su se stesso.
  - Cambiarlo aggiorna `perConto`.
  - In modifica la persona appare come testo, senza poterla cambiare.
- **Lavoro pianificato** (`?lavoro=<id>&dipendente=X`): la voce si legge da `AgendaService.elencoDi(X, data, data)`.
  La "Registra" collega l'intervento al lavoro di X. La validazione del server sull'assegnazione usa già il
  `dipendenteId` passato a `SalvaAsync`.
- **Bozza**: la bozza memorizza anche il dipendente scelto e, ripresa, lo ripristina.
- **Senza rete**: con `perConto` non si accoda. In caso di errore di rete si mostra
  "Per registrare per un'altra persona serve la connessione" e il modulo resta aperto.

La rotta `/mese/intervento/:id` non cambia comportamento.

### 5. Modulo di assenza

`ModuloAssenza` e `ModaleAssenza` ricevono un input `dipendenteId?: number`.

- Con il valore usano `AdminAssenzeService`: `crea` con `dipendenteId`, `modifica` ed `elimina` sugli id admin.
- Senza il valore restano invariati.
- In creazione, dentro la scheda "Ferie o permessi", la persona è quella del campo "Persona" del modulo di
  intervento, condiviso tra le due schede.
- Nei giorni futuri la modale di assenza mostra lo stesso campo "Persona", preimpostato dal filtro.

## Risks / Trade-offs

- **Card dell'Operatore e dell'Amministratore divergono**: le risposte admin hanno una forma diversa.
  → Una funzione di mappatura `InterventoAdmin → Intervento`, con un test Vitest.
- **Confusione su chi si sta modificando**.
  → Il filtro resta sempre visibile in alto. Con un'altra persona il titolo della giornata mostra anche il nome
  (es. "Ieri · Luca Bianchi").
- **Suggerimenti del modulo dell'Amministratore e non della persona scelta**: indirizzi recenti e
  "Come l'ultima volta" possono essere poco pertinenti.
  → Accettato come limite; in futuro si può aggiungere `admin/interventi/suggerimenti?dipendenteId`.
- **Nessun supporto offline per conto di altri**.
  → È coerente con l'uso: correzioni dall'ufficio, con la rete. L'errore è esplicito.
- **Elenco persone dall'endpoint admin delle anagrafiche**: è più pesante del necessario.
  → Si carica una volta per azienda; l'azienda ha 4–5 dipendenti.

## Migration Plan

Nessuna migration: si rilasciano insieme backend (endpoint nuovi e additivi) e frontend.

Il rollback è il rilascio della versione precedente: gli endpoint nuovi non sono usati da altri client.
