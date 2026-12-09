## Decisions

### Database
`Intervento.ChiaveClient uuid NULL`, indice UNIQUE (ChiaveClient) WHERE ChiaveClient IS NOT NULL.
Ricerca per chiave prima dell'insert; violazione di unicità concorrente → rilettura.

### Endpoint
Nessun endpoint nuovo: `POST /api/v1/aziende/{aziendaId}/interventi` accetta `chiaveClient`.
Per il refresh: `GET /api/v1/aziende/{aziendaId}/interventi?dal=&al=` già esistente (ultime 4 settimane).

### Frontend
- Un database IndexedDB per azienda (`rapportini-{aziendaId}`), così chi lavora
  per più aziende non mescola cache e code; il cambio azienda non svuota le altre code.
- `idb` con store: `cataloghi`, `clienti`, `interventi` (cache per data), `coda`
  (`{ chiave, payload, stato: DaInviare|InInvio|DaCorreggere, errore, tentativi, creatoIl }`).
- `ConnessioneService` (signal) da `navigator.onLine` + eventi + ping `/health` con timeout 3 s.
- `CodaService`: invio sequenziale, backoff 5 s · 30 s · 2 min · 10 min; nessun
  Background Sync (supporto non uniforme su iOS): l'invio avviene con app aperta.
- La UI unisce interventi dal server e dalla coda; il totale ore li somma.
- Il riconoscimento di "cliente più vicino" funziona offline (dati locali).
- Service worker: app shell `prefetch`; le API non sono cacheate dal SW (la cache
  la gestisce l'app in IndexedDB, così si conosce l'età dei dati).

## Risks / Trade-offs
- Dati di prezzo assenti sul dispositivo: il calcolo avviene comunque al server
  all'invio, con i prezzi in vigore in quel momento (accettabile: stesso mese).
- iOS può svuotare lo storage di una PWA non usata per settimane: la coda è
  pensata per ore/giorni, non per settimane.
