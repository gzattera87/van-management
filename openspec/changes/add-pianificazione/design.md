## Goals / Non-Goals

**Goals**: pianificare una settimana in pochi minuti; avvisare chi deve lavorare.

**Non-Goals**: pianificazione a minuti con risorse multiple, percorso critico, ottimizzazione matematica.

## Decisions

### D1. Modello
`LavoroPianificato` (`IDiAzienda`): Id, AziendaId, FaseId, DipendenteId, Data, OraInizio time NULL, Minuti int (> 0, multiplo del passo),
Note varchar(500), Sequenza int (per iCalendar), audit, autore, xmin. Una riga è una persona, un giorno, una fase. Una squadra sono più righe:
in green-sheets il lavoro aveva una tabella di assegnazioni, qui inutile perché la fase già le raggruppa.

`FaseCommessa`: si aggiungono NonPrimaDel, EntroIl (date NULL), DipendentePreferitoId NULL, DopoFaseId NULL (stessa commessa, senza cicli).
`RegistrazioneOre.LavoroPianificatoId` NULL. `Dipendente`: PromemoriaAttivi, UltimoPromemoriaIl, TokenCalendario (dal tag).
`Azienda`: PostiOfficina smallint NULL, OrarioPromemoria time default 17:30.

### D2. Avanzamento della fase
```
registrati  = Σ minuti delle ore sulla fase
pianificati = Σ minuti dei lavori da oggi in poi senza ore collegate
residui     = max(0, MinutiPrevisti − registrati − pianificati)       0 se la fase è Fatta
```
Una fase senza minuti previsti (Intervento senza preventivo) non ha residui calcolabili: si pianifica a mano.

La scadenza effettiva di una fase è `EntroIl`, altrimenti `ConsegnaPrevista` della commessa. L'inizio effettivo è il maggiore tra
`NonPrimaDel` e l'arrivo del veicolo (`ArrivatoIl`, altrimenti `ArrivoPrevisto`).

### D3. Occupazione
Persone: capienza = `OreGiornata` − assenze; occupati = minuti pianificati. Oltre il 100% si segnala, non si blocca.
Posti: una commessa occupa un posto da `ArrivatoIl ?? ArrivoPrevisto` a `ConsegnatoIl ?? ConsegnaPrevista`. Senza una delle due date
non si conta e l'app lo segnala. Se `PostiOfficina` è vuoto il controllo non compare.

### D4. Simulazione
Si parte da `SimulatorePianificazione` del tag. Restano: giorni lun-ven non festivi e non passati, capienza, blocchi da almeno 60 minuti,
ordine per scadenza, persona preferita, risultato deterministico, conferma in blocco con 409 se i dati sono cambiati. Cambiano:
- al posto della distanza tra indirizzi, si preferisce chi è già su quella commessa nello stesso giorno o in quello prima;
- una fase con `DopoFaseId` si propone solo dopo l'ultimo giorno previsto della precedente, o subito se è Fatta;
- si escludono le commesse Sospese e quelle senza data di arrivo.

Motivi di esclusione: capienza insufficiente, capienza insufficiente entro la scadenza, inizio dopo la settimana, fase precedente non pianificata,
veicolo senza data di arrivo.

### D5. Notifiche
Firebase Cloud Messaging. Cloud Scheduler chiama `POST /internal/promemoria/esegui` ogni 30 minuti, solo tra le 8 e le 19 dei giorni feriali:
fuori orario Neon resta sospeso e non consuma le ore gratuite. L'endpoint accetta solo il token OIDC dell'account di servizio configurato. Un
errore di invio non annulla il salvataggio del lavoro.

### D6. Calendario
Feed iCalendar privato per persona, come nel tag. Titolo: veicolo e fase. Nessun dato del cliente oltre al titolo della commessa, perché il link
funziona senza accesso.

### D7. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`.

| Metodo | Path |
|---|---|
| GET, POST, PUT, DELETE | /gestione/pianificazione?dal=&al= · /gestione/pianificazione/{id} |
| POST | /gestione/pianificazione/{id}/sposta `{ data, dipendenteId, xmin }` |
| GET | /gestione/pianificazione/da-pianificare · /occupazione?dal=&al= · /posti?dal=&al= |
| POST | /gestione/pianificazione/simula · /conferma |
| GET | /agenda?dal=&al= (propria) |
| GET, POST | /calendario · /calendario/rigenera (proprio) |
| POST, DELETE | /dispositivi |
| GET | `/calendario/{token}.ics` fuori da `/api/v1`, senza accesso |

Da `/agenda` l'Operatore registra le ore con un tocco: il modulo si apre già compilato e collega il lavoro.

## Risks / Trade-offs

- Se le ore non si registrano, i residui restano alti e la simulazione ripropone lavoro già fatto: il promemoria serve anche a questo.
- Su iPhone le notifiche richiedono l'app installata nella schermata Home.
- Le ore gratuite di Neon sono 100 al mese, circa 400 di attività alla potenza minima: con la finestra oraria indicata si resta sotto.
