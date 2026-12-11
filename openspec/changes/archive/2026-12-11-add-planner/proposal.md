## Why

Oggi l'app registra il lavoro **dopo** che è stato fatto, ma la distribuzione dei lavori tra i dipendenti
(chi va da quale cliente, quando) vive su WhatsApp, a voce o su un foglio. L'Amministratore vuole pianificare
gli interventi nell'app e i dipendenti vogliono trovarli sul proprio calendario del telefono con un
promemoria, senza dover aprire l'app per ricordarsene; a fine giornata il lavoro pianificato deve diventare
il rapportino con un tocco.

## What Changes

- Nuova entità **LavoroPianificato**: data, ora di inizio facoltativa (altrimenti giornata intera), cliente e
  indirizzo, attività previste con durata facoltativa, note e uno o più dipendenti assegnati (squadra).
- Nuova scheda **Pianificazione** per l'Amministratore: vista settimanale per dipendente, crea, modifica,
  sposta, duplica, annulla ed elimina lavori; vede per ogni dipendente se il lavoro è da fare, svolto o non
  svolto (data passata senza intervento collegato).
- **Agenda del dipendente** nella scheda Oggi: i lavori pianificati del giorno con il pulsante "Registra",
  che apre il modulo di intervento precompilato (cliente, indirizzo, attività e durate); al salvataggio
  l'intervento resta collegato al lavoro, che risulta svolto per quel dipendente. Più una sezione "Prossimi
  lavori" per i 14 giorni successivi, consultabile anche offline dall'ultima sincronizzazione.
- **Calendario del dipendente**:
  - un **feed iCalendar privato** per dipendente (`webcal://…/calendario/{token}.ics`) a cui iscriversi una
    volta da Google Calendar, iPhone o Outlook; si aggiorna da solo con lavori nuovi, spostati o annullati;
    il link è segreto, rigenerabile e smette di funzionare se il dipendente viene disattivato;
  - un pulsante **"Aggiungi al calendario"** su ogni lavoro, che scarica il file `.ics` del singolo evento;
  - eventi con luogo (indirizzo del cliente), descrizione (attività, note, colleghi) e un avviso
    (`VALARM`) prima dell'inizio.
- **Notifiche push** al dipendente quando un lavoro gli viene assegnato, spostato o annullato (riusando
  FCM e i dispositivi già registrati), così le modifiche arrivano subito anche se il calendario iscritto
  si aggiorna in ritardo.
- `InterventoRequest` riceve il campo facoltativo `lavoroPianificatoId` per collegare l'intervento al lavoro.
- Nessun servizio esterno nuovo e nessun costo: niente email né API di Google Calendar.

## Capabilities

### New Capabilities
- `pianificazione-lavori`: pianificazione dei lavori dei dipendenti da parte dell'Amministratore, agenda del
  dipendente, precompilazione dell'intervento e stato da fare / svolto / non svolto.
- `calendario-dipendente`: feed iCalendar privato per dipendente e file `.ics` del singolo lavoro, con
  gestione del link segreto.

### Modified Capabilities
- `promemoria`: nuove notifiche push di lavoro assegnato, spostato e annullato.
- `ruoli-permessi`: la navigazione dell'Amministratore include la scheda "Pianificazione".

## Impact

- **DB**: tabelle nuove `LavoriPianificati`, `LavoriPianificatiDipendenti`, `LavoriPianificatiAttivita`;
  colonna `TokenCalendario` su `Dipendenti`; migration EF Core.
- **API**: `/api/v1/aziende/{aziendaId}/admin/lavori-pianificati` (CRUD, duplica, annulla),
  `/api/v1/aziende/{aziendaId}/agenda` (lavori del dipendente corrente e file `.ics`),
  `/api/v1/aziende/{aziendaId}/calendario` (link del feed e rigenerazione) e l'endpoint anonimo
  `GET /calendario/{token}.ics`, nuova eccezione esplicita alle rotte sotto `/aziende/{aziendaId}`;
  `POST/PUT interventi` accettano `lavoroPianificatoId`.
- **Backend**: generatore iCalendar (RFC 5545) interno, `ServizioNotifiche` riusato.
- **Frontend**: nuova pagina Pianificazione (admin), sezioni agenda nella scheda Oggi, precompilazione del
  modulo di intervento, voce "Collega al calendario" nel profilo, cache offline dell'agenda.
- **Privacy**: il feed espone nome del cliente e indirizzo a chi possiede il link; niente prezzi né importi.
