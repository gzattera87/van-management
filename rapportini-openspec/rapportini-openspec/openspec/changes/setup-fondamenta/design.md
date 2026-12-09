## Context

Oggi una sola azienda di 4-5 persone, uso quotidiano da smartphone in esterno;
domani forse altre imprese sulla stessa installazione. Hosting a costo zero:
Cloud Run scala a zero, Neon sospende il calcolo dopo l'inattività, Firebase Auth
e Hosting nel piano gratuito. Si riprende l'impostazione di gestione-casa
(JWT Firebase, Cloud Run, Neon, Workload Identity, entità radice nella rotta,
global query filter, FK composite), con `Azienda` al posto di `Abitazione`.

## Goals / Non-Goals

**Goals**
- Modello multi-azienda presente fin dalla prima migration.
- Accesso solo per le persone censite, senza gestire password nel backend.
- Deploy automatico a ogni push su `main`.

**Non-Goals**
- Anagrafica completa dei dipendenti con tariffe: change `add-anagrafiche`.
- Self-service di registrazione di nuove aziende, piani a pagamento, branding per azienda.
- Database o schema separato per azienda (si usa la colonna AziendaId: con
  poche aziende piccole è la soluzione più economica e semplice).

## Decisions

### Struttura repository
```
/backend
  Rapportini.sln
  src/Rapportini.Domain          entità, enum, calcolo importi (nessuna dipendenza)
  src/Rapportini.Infrastructure  DbContext, configurazioni EF, migrations, servizi esterni
  src/Rapportini.Api             Minimal API, endpoint per feature, auth, DI
  tests/Rapportini.Tests         xUnit + WebApplicationFactory + Testcontainers
/frontend                        Ionic + Angular
/openspec
```

### Modello
```
Utente 1──* Dipendente *──1 Azienda 1──* (TipoAttivita, Attrezzatura, Mezzo, Cliente,
        (UtenteId NULL)                     Intervento, PeriodoMensile, ...)
```

#### Utente
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| FirebaseUid | varchar(128) | NOT NULL, UNIQUE |
| Email | varchar(256) | NOT NULL |
| NomeVisualizzato | varchar(100) | NULL |
| GestorePiattaforma | boolean | NOT NULL default false |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

#### Azienda
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| RagioneSociale | varchar(120) | NOT NULL |
| PartitaIva | varchar(11) | NULL |
| Attiva | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

I parametri dell'azienda (costo al km, IVA, sede, orario promemoria...) sono
colonne di `Azienda`, aggiunte dalle change successive: relazione 1:1, niente
tabella separata.

#### Dipendente (colonne di questa change)
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| UtenteId | int | NULL, FK → Utente |
| Nome | varchar(60) | NOT NULL |
| Cognome | varchar(60) | NOT NULL |
| Email | varchar(256) | NOT NULL |
| Ruolo | smallint | NOT NULL (Amministratore=1, Operatore=2) |
| RegistraOre | boolean | NOT NULL default true |
| Attivo | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (AziendaId, lower(Email)); UNIQUE (AziendaId, UtenteId) WHERE UtenteId IS NOT NULL;
UNIQUE (AziendaId, Id) per le FK composite; (UtenteId).

### Azienda corrente: rotta esplicita
```csharp
var api = app.MapGroup("/api/v1").RequireAuthorization();
api.MapGroup("/me").MapMe();
api.MapGroup("/piattaforma").RequireAuthorization("GestorePiattaforma").MapPiattaforma();

var azienda = api.MapGroup("/aziende/{aziendaId:int}")
    .AddEndpointFilter<MembroAziendaFilter>();
azienda.MapGroup("/interventi").MapInterventi();          // operatore e admin
var admin = azienda.MapGroup("/admin").RequireAuthorization("Amministratore");
admin.MapGroup("/dipendenti").MapAdminDipendenti();
```
`MembroAziendaFilter`: legge `aziendaId`, cerca il Dipendente attivo con
(AziendaId, UtenteId) in un'azienda attiva (cache in memoria per (utenteId,
aziendaId), TTL 60 s, invalidata quando l'admin modifica un dipendente);
se assente → 404; altrimenti valorizza `IAziendaCorrente { int Id }` e
`IDipendenteCorrente { int Id; RuoloDipendente Ruolo; bool RegistraOre }` e aggiunge
il claim di ruolo per la policy "Amministratore". Il ruolo non va nei custom claims
Firebase: un cambio ha effetto senza attendere il refresh del token.

### Isolamento dati
- Le entità di dominio implementano `IDiAzienda { int AziendaId }`.
- `RapportiniDbContext` riceve `IAziendaCorrente` e applica a tutte le
  `IDiAzienda` il global query filter `e => e.AziendaId == aziendaCorrente.Id`.
- In `SaveChanges` valorizza AziendaId sulle entità nuove e rifiuta (eccezione →
  500, è un bug) modifiche con AziendaId diverso dall'azienda corrente.
- I validatori verificano i riferimenti con query già filtrate: un Id di
  un'altra azienda "non esiste" → 400.
- FK composite (AziendaId, XId) → X(AziendaId, Id) su Intervento (Dipendente,
  Cliente, Mezzo), IndirizzoCliente (Cliente), e tabelle principali; ogni tabella
  referenziata ha UNIQUE (AziendaId, Id).
- Fuori da una richiesta di azienda (job, piattaforma, test) si usa
  `IgnoreQueryFilters()` in modo esplicito e circoscritto.

### Collegamento utente ↔ dipendenti (middleware dopo l'autenticazione)
1. legge `user_id`, `email`, `email_verified`; se non verificata → 403 `email-non-verificata`;
2. cerca l'Utente per FirebaseUid, altrimenti lo crea; aggiorna email e nome se cambiati;
3. collega i Dipendenti con `lower(Email)` uguale e `UtenteId IS NULL` (UPDATE, una query);
4. bootstrap: se non esiste alcuna Azienda e l'email coincide con `Bootstrap:AdminEmail`
   → crea Azienda "La mia azienda", Dipendente Amministratore collegato,
   `GestorePiattaforma = true`, dati iniziali (`IDatiInizialiAzienda`), in transazione;
5. valorizza `IUtenteCorrente`. Cache per UID (60 s) per evitare i passi 2-3 a ogni richiesta.

`IDatiInizialiAzienda` è il punto di estensione per i dati di esempio di una nuova
azienda (attività, attrezzature: `add-anagrafiche`); usato dal bootstrap e dalla
creazione da piattaforma.

### Validazione JWT Firebase
```
Authority = https://securetoken.google.com/{projectId}
ValidIssuer = https://securetoken.google.com/{projectId}
ValidAudience = {projectId}
```

### Endpoint di questa change
| Metodo | Path | Note |
|---|---|---|
| GET | /health | anonimo |
| GET | /api/v1/me | utente + `aziende[]` con ruolo |
| GET | /api/v1/piattaforma/aziende | Gestore |
| POST | /api/v1/piattaforma/aziende | `{ ragioneSociale, amministratore: { nome, cognome, email } }` |
| POST | /api/v1/piattaforma/aziende/{id}/disattiva · /riattiva | Gestore |

### Frontend
- SDK `firebase` modulare in `AuthService` (signal), Google ed email/password;
  pagine Login, Registrazione, Password dimenticata, "Account non abilitato".
- `SessioneService` con `/me`; `AziendaCorrenteService` (signal) inizializzato da
  `/me` e da Capacitor Preferences; i servizi di feature costruiscono gli URL da
  `aziendaId()`. Selettore nell'header solo se `aziende.length > 1`.
- Guard di autenticazione, `soloAmministratore` (ruolo nell'azienda corrente),
  `soloGestore`; pagina "Piattaforma" minimale (elenco e creazione).
- Interceptor Bearer; un 404 su rotte di azienda dopo un cambio di permessi →
  ricarica `/me`.
- Service worker: cache app shell, dati API in modalità `freshness`.

### Cold start
Prima richiesta 1–3 s. Mitigazioni: `PublishReadyToRun`, immagine chiseled,
endpoint Neon `-pooler`, skeleton loader nell'app.

## Risks / Trade-offs

- Un errore nel filtro per azienda esporrebbe dati di altri: filtro globale +
  FK composite + test di isolamento su ogni endpoint (helper di test riusabile:
  crea due aziende e verifica 404/400 incrociati).
- Cloud Run richiede un account di fatturazione → budget alert a 1 €, `max-instances=2`.
- Cache di appartenenza: dopo una disattivazione l'accesso può durare fino a 60 s.
