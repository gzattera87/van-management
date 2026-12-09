## Decisions

### Tabelle
#### DispositivoNotifiche
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| UtenteId | int | FK → Utente, NOT NULL |
| TokenFcm | varchar(512) | NOT NULL, UNIQUE |
| UserAgent | varchar(200) | NULL |
| UltimoUsoIl | timestamptz | NOT NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

`Dipendente`: `PromemoriaAttivi boolean NOT NULL default true`, `UltimoPromemoriaIl date NULL`.
`Azienda`: `OrarioPromemoria time NOT NULL default '18:30'`, `FusoOrario varchar(40) NOT NULL default 'Europe/Rome'`.

I dispositivi sono dell'**Utente** (un telefono, anche se lavora per più aziende);
preferenze, orario e ultimo invio sono per **Dipendente/Azienda**. Un utente
dipendente di due aziende può ricevere un promemoria per ciascuna: il testo riporta
il nome dell'azienda quando l'utente ne ha più di una.

### Pianificazione
Cloud Scheduler: job `promemoria` `*/15 * * * 1-5` timezone `Europe/Rome`, e job
`chiusura-mese` `0 9 3 * *`, entrambi `POST` all'URL Cloud Run con OIDC
(audience = URL del servizio, service account `scheduler-invoker`).
Cloud Scheduler ha una quota gratuita di pochi job per account di fatturazione:
due job restano nella soglia (verificare la pagina prezzi).
Il backend valida il token Google OIDC con uno schema JWT separato
(`Authority = https://accounts.google.com`, audience configurata, `email` = SA atteso).

L'esecuzione `promemoria` scorre le aziende attive (`IgnoreQueryFilters` esplicito,
un'azienda alla volta) e invia solo se l'ora locale nel `FusoOrario` dell'azienda ha superato `OrarioPromemoria`
e `UltimoPromemoriaIl < oggi`: tollera ritardi e ripetizioni del job (idempotente).

### Invio
`FirebaseAdmin` (`FirebaseMessaging.SendEachAsync`) con credenziali del service
account di runtime (stesso progetto Firebase o ruolo concesso cross-project, come in
gestione-casa). Payload `webpush` con `fcm_options.link` alla rotta dell'app.

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| POST | /api/v1/dispositivi | `{ tokenFcm }` upsert |
| DELETE | /api/v1/dispositivi/{tokenFcm} | |
| PUT | /api/v1/aziende/{aziendaId}/preferenze | `{ promemoriaAttivi }` del dipendente corrente |
| POST | /internal/promemoria/esegui | OIDC |
| POST | /internal/promemoria/chiusura-mese | OIDC |

### Frontend
`firebase/messaging` con `firebase-messaging-sw.js` affiancato al service worker
Angular (scope distinti o import nello stesso SW, da verificare con uno spike).
Su iOS l'app spiega come aggiungerla alla schermata Home prima di chiedere il permesso.

**Esito dello spike (0.1): un solo service worker, quello Angular.** Niente
`firebase-messaging-sw.js`. Il service worker Angular (`ngsw-worker.js`, scope radice)
gestisce già `push` e `notificationclick`: mostra `notification` del payload (titolo,
testo, icona, `data`) e al tocco esegue `data.onActionClick.default`. Il backend manda
quindi `webpush.notification` con
`data.onActionClick.default = { operation: "navigateLastFocusedOrOpen", url: <rotta> }`
(più `fcm_options.link` assoluto). Il client ottiene il token con
`getToken(messaging, { vapidKey, serviceWorkerRegistration: await navigator.serviceWorker.ready })`,
cioè con la registrazione di ngsw. Un solo SW nello scope radice è anche ciò che serve su iOS
(PWA aggiunta alla schermata Home, iOS 16.4+). Limiti: le notifiche funzionano solo nella
build di produzione (ngsw è spento in sviluppo e negli e2e) e richiedono la chiave VAPID
in `environment.vapidKey`. La prova sui dispositivi reali (Android Chrome, iPhone) resta
manuale, dopo il deploy.

Le rotte delle notifiche portano l'azienda (`/oggi/nuovo?azienda=3`): il guard
`aziendaDaLink` sulle pagine della shell passa a quell'azienda e prosegue senza il parametro.
Preferenza e stato del dispositivo sono nella sezione "Promemoria" del menu laterale (il
"profilo"); l'orario lo imposta l'amministratore in Impostazioni.
