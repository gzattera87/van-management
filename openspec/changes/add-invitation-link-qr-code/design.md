# Design

## Context

Motivazione in `proposal.md`. Lo stato attuale da cui si parte:

- `Dipendente` (con `AziendaId`, `UtenteId` nullable, `Email` sempre minuscola, UNIQUE `(AziendaId, Email)`) viene creato dall'Amministratore in `Funzionalita/Dipendenti.cs`. Il collegamento all'`Utente` avviene solo per email: in `UtenteMiddleware` a ogni accesso e in `DipendentiEndpoints.CollegaAsync` alla creazione o al cambio email.
- Gli accessi di un utente a un'azienda sono in cache (`CacheAccessi`, TTL 60 s) e si invalidano per azienda con `InvalidaAzienda`.
- Esiste già un segreto nell'URL per il dipendente: `TokenCalendario` (feed iCalendar anonimo). L'invito invece richiede login, quindi resta sotto `/api/v1`.
- Il DbContext applica il filtro sull'azienda corrente e controlla `AziendaId` in `SaveChanges`. Le rotte fuori da `/aziende/{aziendaId}` (come `/me`) non hanno un'azienda corrente.
- Frontend: `authGuard` carica `/me` e manda a `/non-abilitato` chi non ha aziende; il login torna a `/`. La scheda dipendente è `ModaleDipendente` in `pagine/anagrafiche/modali.ts`. La condivisione file usa la Web Share API (`core/file.ts`).
- Il riferimento è l'invito di gestione-casa (`InvitiEndpoints.cs`, `LinkInviti.cs`, `invito.page.ts`, `invito-in-sospeso.ts`). Qui però l'invito è **per un dipendente già censito**, non per un ruolo generico.

## Goals / Non-Goals

**Goals:**
- Un invito personale per dipendente, con link e QR code, che collega l'account anche con un'email diversa.
- Stesso schema di sicurezza di gestione-casa: codice casuale, scadenza, uso singolo, revoca, 410 uniforme, rate limiting.
- Rientro trasparente dopo login o registrazione.

**Non-Goals:**
- Inviti generici che creano un nuovo dipendente: il dipendente lo crea sempre l'Amministratore.
- Invio dell'invito per email dal backend (nessun servizio email): si condivide dal telefono dell'Amministratore.
- Deep link nell'app nativa Capacitor (Android App Links / iOS Universal Links): il link apre la PWA nel browser.
- Lettore QR dentro l'app: si usa la fotocamera del telefono.

## Decisions

### 1. Tabella `InvitiDipendenti` separata, non colonne su `Dipendente`

Entità `InvitoDipendente`, tabella `InvitiDipendenti` (al plurale come le altre). Una riga per invito, con storico di uso e revoca. È l'alternativa alla colonna `TokenInvito` su `Dipendente` (come `TokenCalendario`), scartata perché perde chi ha accettato, quando, e chi ha generato l'invito. Serve anche per il controllo di concorrenza sull'uso.

| Colonna | Tipo | Vincoli |
|---|---|---|
| `Id` | `int` | PK, IDENTITY |
| `AziendaId` | `int` | NOT NULL, FK → `Azienda` |
| `DipendenteId` | `int` | NOT NULL, FK composita `(AziendaId, DipendenteId)` → `Dipendente(AziendaId, Id)`, `ON DELETE CASCADE` |
| `Codice` | `varchar(32)` | NOT NULL, UNIQUE |
| `ScadeIl` | `timestamptz` | NOT NULL |
| `UsatoIl` | `timestamptz` | NULL |
| `UsatoDaUtenteId` | `int` | NULL, FK → `Utente`, `NO ACTION` |
| `RevocatoIl` | `timestamptz` | NULL |
| `CreatoDaId` | `int` | NOT NULL, FK → `Dipendente`, `RESTRICT` |
| `CreatoIl`, `ModificatoIl` | `timestamptz` | audit standard |

- CHECK `CK_InvitoDipendente_Uso`: `("UsatoIl" IS NULL) = ("UsatoDaUtenteId" IS NULL)`.
- Indice parziale UNIQUE su `DipendenteId` `WHERE "UsatoIl" IS NULL AND "RevocatoIl" IS NULL`: al massimo un invito aperto per dipendente (uno scaduto conta come aperto finché non se ne genera un altro, che lo revoca).
- Implementa `IDiAzienda` e `IConAudit`. Costanti di dominio: `LunghezzaCodice = 32`, `Validita = 7 giorni`.
- `Codice`: 32 caratteri base64url da 24 byte di `RandomNumberGenerator` (192 bit), lo stesso generatore usato per `TokenCalendario` se riutilizzabile, altrimenti un `GeneratoreCodici` come in gestione-casa.

### 2. Endpoint

Amministratore, nel gruppo `admin` (policy `Amministratore`, filtro azienda attivo):

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito` | — | 200 `InvitoDto` se c'è un invito valido; 204 se non c'è; 404 se il dipendente non esiste nell'azienda |
| POST | `/api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito` | — | 201 `InvitoDto`; 409 se collegato o disattivato; 404 |
| DELETE | `/api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito` | — | 204; 404 se non c'è un invito aperto |

`InvitoDto { id, link, scadeIl, creatoIl, creatoDaNome }`.

POST revoca l'eventuale invito aperto e crea il nuovo nella stessa `SaveChanges`. Prima aggiorna con `RevocatoIl`, poi inserisce, così l'indice parziale non scatta.

Utente autenticato, fuori dal gruppo azienda, con `RequireRateLimiting("inviti")`:

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/api/v1/inviti/{codice}` | — | 200 `AnteprimaInvitoDto`; 410 |
| POST | `/api/v1/inviti/{codice}/accetta` | — | 200 `{ aziendaId }`; 409; 410 |

`AnteprimaInvitoDto { aziendaId, ragioneSociale, nomeDipendente, invitanteNome, scadeIl, giaCollegato }`. `nomeDipendente` è "Nome Cognome"; `invitanteNome` è il nome del dipendente `CreatoDaId`; `giaCollegato` vale true se il dipendente è già collegato all'utente corrente (in quel caso l'app offre "Apri" invece di "Accetta").

"Valido" vuol dire: `UsatoIl IS NULL AND RevocatoIl IS NULL AND ScadeIl > now`, dipendente `Attivo` e `UtenteId IS NULL`, azienda `Attiva`. Unica eccezione, solo per l'anteprima (GET `/api/v1/inviti/{codice}`): se il dipendente è già collegato **all'utente corrente** la risposta è 200 con `giaCollegato = true`. Succede quando l'email dell'account è quella della scheda, perché `UtenteMiddleware` collega la persona già alla prima chiamata; senza l'eccezione vedrebbe "Invito non più valido". L'accettazione e l'invito mostrato all'Amministratore richiedono sempre `UtenteId IS NULL`. Qualunque altro caso, codice inesistente compreso, dà lo stesso 410 ProblemDetails "Invito non più valido", così non si distingue un codice esistente da uno inventato. Le query usano `IgnoreQueryFilters()` perché non c'è un'azienda corrente.

### 3. Accettazione atomica senza `SaveChanges`

Fuori dal gruppo azienda, `SaveChanges` non ha un'azienda corrente da controllare. Come nel feed del calendario si potrebbe chiamare `ctx.ImpostaAzienda`, ma è più semplice e robusto fare tutto con aggiornamenti condizionati in una transazione:

1. Si legge l'invito valido (Id, AziendaId, DipendenteId).
2. Controlli → 409, invito non consumato:
   - l'utente è già collegato a un **altro** dipendente della stessa azienda: "Il tuo account è già collegato a un altro dipendente di questa azienda";
   - l'email dell'utente (minuscola) è già di un altro dipendente della stessa azienda: "Email già usata da un altro dipendente dell'azienda".
3. `ExecuteUpdate` su `InvitoDipendente` con la condizione di validità → imposta `UsatoIl`, `UsatoDaUtenteId`. Se aggiorna 0 righe → 410, perché un'altra accettazione è arrivata prima.
4. `ExecuteUpdate` su `Dipendente WHERE Id = @id AND UtenteId IS NULL AND Attivo` → `UtenteId = @utente`, `Email = @emailUtente`, `ModificatoIl = now`. Se aggiorna 0 righe → rollback e 410. Una violazione di UNIQUE `(AziendaId, Email)` → rollback e 409.
5. Commit, poi `CacheAccessi.InvalidaAzienda(aziendaId)`, così l'accesso vale subito.

Alternativa scartata: lasciare l'email invariata. Sarebbe più semplice, ma l'Amministratore vedrebbe un'email che non è quella con cui la persona accede. Inoltre un futuro "cambio email" partirebbe da un dato sbagliato. Allineando l'email, il collegamento per email in `UtenteMiddleware` resta coerente.

### 4. Revoca implicita in `Dipendenti.cs`

In `ImpostaAttivoAsync(attivo: false)` e nel PUT con `cambioEmail`, si imposta `RevocatoIl = now` sugli inviti aperti del dipendente (`ExecuteUpdate` o modifica tracciata nella stessa `SaveChanges`). La riattivazione non ripristina l'invito.

### 5. Costruzione del link

Un piccolo servizio `LinkApp`, l'equivalente di `LinkInviti` in gestione-casa:

- usa l'header `Origin` se è tra le origini CORS ammesse (in sviluppo `http://localhost:8100`);
- altrimenti `Notifiche:UrlApp`, poi `https://{Firebase:ProjectId}.web.app`.

Restituisce `{base}/invito/{codice}`. Si estrae la lista delle origini oggi calcolata inline in `Program.cs` in un metodo condiviso tra CORS e `LinkApp`. `ClientFcm.LinkAssoluto` resta com'è.

### 6. Rate limiting

`builder.Services.AddRateLimiter` con una policy `"inviti"`: fixed window di 10 richieste al minuto, partizionata per UID Firebase (claim `sub`) o, in mancanza, per IP. Rifiuto con 429 ProblemDetails. `app.UseRateLimiter()` va dopo `UseAuthentication`. È il primo rate limiter del progetto e si applica solo a questo gruppo.

### 7. QR code generato sul client

Si usa la libreria npm `qrcode` (MIT, senza dipendenze runtime pesanti) con `QRCode.toString(link, { type: 'svg', errorCorrectionLevel: 'M', margin: 2 })`. Il risultato si mostra come SVG inline sanificato tramite un `data:` URL in `<img>`, quindi senza `innerHTML`.

Alternative scartate:
- API esterne (es. `api.qrserver.com`): manderebbero il codice segreto a terzi e non funzionano senza rete.
- Generazione lato backend: aggiunge una dipendenza .NET e una chiamata in più per nulla.

### 8. Frontend

- **Componente `InvitoDipendente`** (`pagine/anagrafiche/invito-dipendente.ts`), usato in `ModaleDipendente` quando `dato.attivo && !dato.collegato`:
  - all'apertura chiama GET: se c'è un invito lo mostra, altrimenti mostra il pulsante "Invita con link o QR";
  - mostra il QR (circa 240 px, sfondo bianco anche in tema scuro), il link, "Valido fino al dd/MM";
  - pulsanti "Condividi" (`navigator.share({ title, text, url })`, con fallback `navigator.clipboard.writeText` e toast "Link copiato"), "Copia link", "Nuovo invito", "Revoca invito";
  - senza connessione (`ConnessioneService`) i pulsanti che chiamano l'API sono disabilitati e compare "Serve la connessione per creare l'invito".
- **`DipendentiService` / `AnagraficheService`**: metodi `invito(id)`, `generaInvito(id)`, `revocaInvito(id)`, `anteprimaInvito(codice)`, `accettaInvito(codice)`.
- **Rotta `invito/:codice`** fuori dalla shell e senza `authGuard`, con `InvitoPage` in `pagine/invito/`, sul modello di gestione-casa:
  - senza sessione salva il codice con `salvaInvitoInSospeso` (Preferences) e va a `/login`;
  - con sessione attende lo sblocco biometrico, carica l'anteprima e offre "Accetta" o "Non sono io".
  - "Accetta": dopo l'accettazione ricarica `/me` (`SessioneService.carica`), imposta l'azienda (`AziendaCorrenteService.imposta`) e va alla scheda iniziale. Il 410 mostra lo stato "Invito non più valido".
- **`authGuard`**: dopo `auth.pronto` e con sessione, se c'è un invito in sospeso lo prende e restituisce `/invito/{codice}`. Questo copre il rientro dal login, dalla registrazione con verifica email e dalla pagina non-abilitato. Il guard va eseguito prima del redirect a `/non-abilitato`.
- **`NonAbilitatoPage`**: aggiunge il testo sull'invito.
- **Service worker**: `/invito/**` deve essere servito da `index.html` in navigazione. È già il comportamento di `navigationUrls` di default; si verifica in `ngsw-config.json` e nel rewrite di Firebase Hosting.

## Risks / Trade-offs

- [Chi riceve il link può inoltrarlo a un'altra persona] → Uso singolo, scadenza a 7 giorni, revoca, e l'anteprima mostra il nome del dipendente con "Non sono io". L'Amministratore vede "Collegato" nella lista e può disattivare o cambiare email.
- [Accettare cambia l'email del dipendente, che è anche l'identità per il collegamento futuro] → È l'effetto voluto; il conflitto con un'altra email dell'azienda dà 409 senza consumare l'invito.
- [Indice parziale UNIQUE e "revoca, poi crea" nella stessa `SaveChanges`: EF potrebbe ordinare INSERT prima dell'UPDATE] → Si revoca con `ExecuteUpdate` prima di aggiungere il nuovo invito, nella stessa transazione.
- [Rate limiter in memoria con max 2 istanze Cloud Run] → Il limite effettivo può arrivare a 20 al minuto: accettabile, il codice ha 192 bit.
- [Le cache degli accessi sono per istanza] → `InvalidaAzienda` agisce solo sull'istanza che ha servito l'accettazione; sull'altra il TTL è di 60 s. È lo stesso compromesso già accettato per la gestione dei dipendenti. Lo scenario "effetto immediato" è soddisfatto perché il primo accesso non era in cache (risposta negativa).
- [Nuova dipendenza npm] → `qrcode` è piccola e stabile, caricata solo nel chunk lazy della gestione.

## Migration Plan

1. Migration EF `AddInvitiDipendenti`: crea la tabella, gli indici e il CHECK. È additiva, senza dati da migrare.
2. Deploy dell'API prima della PWA: i nuovi endpoint non rompono i client esistenti.
3. Rollback: si torna alla versione precedente dell'API e della PWA. La tabella resta inutilizzata, oppure `dotnet ef migrations remove` se non ancora in produzione.

## Open Questions

- Il testo di condivisione può citare anche il nome del dipendente ("Ciao Luca, …")? Si decide in fase di implementazione, senza impatto sulle spec.
