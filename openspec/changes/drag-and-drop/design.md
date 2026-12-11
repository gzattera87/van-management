# Design

## Context

- La vista settimanale di `pagine/pianificazione/pianificazione.page.ts` ha due rese: su schermo largo (`min-width: 900px`) una `<table>` con una riga per dipendente e una cella `dipendente × giorno` che contiene un `<button class="voce">` per ogni assegnazione; sul telefono un `ion-list` con un `ion-list-header` per giorno seguito dagli `ion-item` dei lavori.
- Oggi lo spostamento si fa con `PUT /admin/lavori-pianificati/{id}`, che richiede l'intero `LavoroPianificatoRequest` (cliente, indirizzo, attività, note, voce...) e passa da `ValidatoreLavoro`, che riconvalida anche riferimenti disattivati. Il PUT gestisce già: lock della riga (`BloccaAsync`), `Sequenza++` per l'iCalendar, 409 se si toglie un assegnato con intervento collegato, notifiche via `Istantanea` + `NotificheLavori.Avvisi`.
- Il frontend non ha librerie di drag & drop (`@angular/cdk` non è installato). La PWA si usa soprattutto su telefono (touch) e l'Amministratore anche da PC (mouse).
- Nessun dato nuovo da salvare: lo spostamento modifica solo `LavoriPianificati.Data` e le righe di `AssegnazioniLavoro`. Nessuna migration.

## Goals / Non-Goals

**Goals:**
- Spostamento atomico, lato server, di data e/o di un assegnato, con controllo di vista non aggiornata.
- Un'unica implementazione di drag & drop che funzioni con mouse e touch, senza rompere il tocco che apre il modulo e lo scorrimento.
- Effetto visibile subito (aggiornamento ottimistico) e annullabile.

**Non-Goals:**
- Ordinamento dei lavori dentro la cella (l'ordine resta per ora di inizio).
- Drag & drop nella vista mensile, nella Lista, tra settimane, sulle proposte della simulazione.
- Cambio dell'ora di inizio trascinando.

## Decisions

### 1. Endpoint dedicato `sposta` invece del PUT

`POST /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/{id}/sposta` (policy Amministratore, già sul gruppo `/admin`).

Request (`SpostaLavoroRequest`):

| campo | tipo | note |
|---|---|---|
| `data` | `DateOnly` | obbligatoria; nuova data (può coincidere con l'attuale) |
| `daDipendenteId` | `int?` | assegnato da sostituire; insieme ad `aDipendenteId` o entrambi assenti |
| `aDipendenteId` | `int?` | nuovo assegnato |

Response: `200 LavoroPianificatoDto` (stesso DTO di GET/PUT, senza importi).

Errori:
- 400 (ValidationProblem): `data` mancante; solo uno dei due id indicato; `aDipendenteId` inesistente nell'azienda (filtro globale → "non trovato"), disattivato o con `RegistraOre = false`.
- 404: lavoro inesistente o di un'altra azienda; utente non membro (filtro esistente).
- 403: Operatore (policy esistente).
- 409 (`Esiti.Conflitto`): lavoro Annullato (`LavoroAnnullato`); almeno un'assegnazione con `InterventoId` (nuovo messaggio "Il lavoro è già stato registrato: modificalo dal modulo"); `daDipendenteId` non più assegnato ("La pianificazione è cambiata: ricarica la settimana"); `aDipendenteId` già assegnato ("<Nome> è già assegnato a questo lavoro").

Flusso: transazione → `BloccaAsync(condiviso: false)` → `PerModificaAsync` → controlli → `prima = Istantanea(...)` → `l.Data = req.Data`; sostituzione dell'assegnazione (rimozione di quella di `daDipendenteId`, aggiunta di una nuova `AssegnazioneLavoro` per `aDipendenteId`) → se nulla è cambiato si risponde col DTO senza salvare né notificare → `Sequenza++`, `ModificatoDaId` → `SaveChanges` → commit → `NotificaAsync(prima, dopo)`.

Perché non il PUT: il client dovrebbe ricostruire e rinviare tutto il lavoro (rischio di sovrascrivere modifiche concorrenti a note o attività) e il PUT riconvalida cliente, indirizzo, attività e voce, rifiutando lo spostamento di un lavoro il cui cliente è stato nel frattempo disattivato. L'endpoint dedicato tocca solo data e un'assegnazione e, con `daDipendenteId`, rileva una vista non aggiornata (409). Alternativa scartata: `PATCH` generico sul lavoro — più ampio del necessario.

Il blocco "nessun intervento collegato" è più severo del PUT (che consente di cambiare la data di un lavoro già svolto da qualcuno): con un gesto rapido come il trascinamento si evita di allontanare per errore il lavoro dalla data dell'intervento registrato; resta possibile dal modulo.

### 2. `@angular/cdk/drag-drop` per mouse e touch

Si aggiunge `@angular/cdk` (stessa major di Angular, 22.x) usando solo `DragDropModule` (`cdkDropListGroup`, `cdkDropList`, `cdkDrag`).

- **Griglia**: `cdkDropListGroup` sulla `<table>`; ogni `<td>` è un `cdkDropList` con `cdkDropListData = { data, dipendenteId }` e `cdkDropListSortingDisabled` (niente riordino interno). Ogni `button.voce` di un lavoro è `cdkDrag` con `cdkDragData = { lavoro, dipendenteId }`, `cdkDragDisabled` se non trascinabile, `cdkDragStartDelay = { touch: 300, mouse: 0 }` (su tablet la griglia scorre in orizzontale). `cdkDropListEnterPredicate` rifiuta le celle di un dipendente già assegnato al lavoro trascinato (tranne la riga di origine).
- **Elenco telefono**: ogni giorno (header + item) è avvolto in un `cdkDropList` con `data` del giorno; gli `ion-item` sono `cdkDrag` con `cdkDragStartDelay = { touch: 400, mouse: 0 }` (senza `cdkDragLockAxis`: con l'asse bloccato il rilascio sulla barra dei giorni, che è orizzontale, userebbe sempre la x di partenza). Durante il trascinamento (`cdkDragStarted`) compare in fondo una **barra fissa con i 7 giorni** (`Lun 9`…`Dom 15`), ciascuno un `cdkDropList` collegato: risolve lo scorrimento automatico, che con lo scroll interno allo shadow DOM di `ion-content` non è affidabile.
- Alternativa scartata: HTML5 Drag and Drop nativo — supporto touch disomogeneo (iOS Safari/PWA) e anteprima non personalizzabile. Scartata anche una libreria esterna non Angular: CDK è manutenuto dal team Angular e già compatibile con standalone/signals.

Trascinabile ⇔ `!anteprima() && !confermando() && lavoro.stato !== 'Annullato' && lavoro.dipendenti.every(a => a.interventoId == null)`. Le proposte non hanno `cdkDrag`.

Tocco vs trascinamento: CDK non avvia il drag sotto la soglia di 5 px, quindi il `click` che apre il modulo resta; dopo un `cdkDragEnded` si ignora il `click` immediatamente successivo (flag di una frazione di secondo) per non aprire il modulo al rilascio.

### 3. Logica di rilascio, conferma e annullamento nella pagina

Funzione pura in `core/pianificazione.service.ts` (testabile con Vitest):
`spostamento(lavoro, origine: { data, dipendenteId? }, destinazione: { data, dipendenteId? }) → { data, daDipendenteId?, aDipendenteId? } | null` — `null` se destinazione = origine o se il dipendente di destinazione è già assegnato.

Al `cdkDropListDropped`:
1. calcolo dello spostamento; `null` → nessuna azione;
2. se cambia la data e il lavoro ha altri assegnati oltre all'origine → `AlertController` "Spostare il lavoro a <giorno>? Il lavoro si sposta anche per <nomi>" con Annulla/Sposta;
3. aggiornamento ottimistico del signal dei lavori (data e assegnazione) e chiamata `PianificazioneService.sposta(id, req)`;
4. successo → sostituzione del lavoro con il DTO restituito, ricarica della sola occupazione, toast "Lavoro spostato" con pulsante **Annulla** (durata 5 s) che chiama `sposta` con la richiesta inversa (`data` originale, `daDipendenteId = aDipendenteId`, `aDipendenteId = daDipendenteId`) senza nuova conferma;
5. errore → toast con `messaggioErroreApi` e `carica()` della settimana.

Durante la chiamata il trascinamento è disattivato (`spostando` signal) per evitare spostamenti sovrapposti dello stesso lavoro.

### 4. Accessibilità

Il drag & drop è una scorciatoia: lo stesso risultato resta ottenibile da tastiera e lettore di schermo con il modulo del lavoro (data e dipendenti). Le voci trascinabili hanno `aria-description="Trascina per spostare"`; il livello di occupazione aggiornato resta leggibile come testo.

## Risks / Trade-offs

- [Pressione prolungata in conflitto con lo scorrimento o con il menu contestuale del browser] → ritardo touch 400 ms, `-webkit-touch-callout: none` e `user-select: none` sulle voci trascinabili; scenario e2e con emulazione touch.
- [Dimensione del bundle] → si importa solo `@angular/cdk/drag-drop` nella pagina di pianificazione (lazy), qualche decina di KB.
- [Undo che genera notifiche doppie (spostato e poi rispostato)] → accettato: le notifiche sono informative e l'ultima riflette lo stato vero; non si introduce un ritardo di invio.
- [Undo dopo che un altro utente ha modificato il lavoro] → il server risponde 409 come per ogni vista non aggiornata e la pagina ricarica.
- [Aggiornamento ottimistico divergente dal server] → si sostituisce sempre il lavoro con il DTO restituito e si ricarica l'occupazione; in errore si ricarica tutta la settimana.
- [Lavoro di giornata intera spostato su un giorno pieno o su un'assenza] → consentito come oggi dal modulo; l'indicatore di occupazione passa a Oltre e la vista segnala "Assente".

## Migration Plan

Nessuna migration né modifica di dati. Deploy normale di API e PWA; l'endpoint nuovo è additivo, quindi una PWA vecchia in cache continua a funzionare. Rollback: ripristino della versione precedente del frontend (l'endpoint può restare).
