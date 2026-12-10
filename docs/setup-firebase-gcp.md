# Rapportini — configurazione di Firebase e GCP, passo passo

Copre i task 1.x e i prerequisiti del 6.x della change `setup-fondamenta`.

**Scelta: un solo progetto.** Un progetto Firebase *è* un progetto Google Cloud:
Auth, Hosting, Cloud Run, Artifact Registry e Secret Manager stanno tutti nello stesso
progetto. Rispetto a gestione-casa (due progetti) si evitano i permessi incrociati,
e più avanti FCM (promemoria) e le API Maps funzionano senza configurazioni extra.
Il progetto passa al piano Blaze (a consumo), ma con questi volumi si resta
nelle soglie gratuite; il budget alert fa da rete di sicurezza.

I comandi sono per **PowerShell** su Windows (terminale di VS Code).

---

## 0. Prerequisiti (una volta)

1. Installa **Google Cloud CLI**: https://cloud.google.com/sdk/docs/install → al termine `gcloud init`.
2. Installa **Firebase CLI**: `npm install -g firebase-tools`
3. Accedi con lo stesso account Google su entrambe:
   ```powershell
   gcloud auth login
   firebase login
   ```
4. Crea il repository GitHub vuoto (es. `gzattera87/gestione-verde`).

---

## 1. Crea il progetto Firebase

1. Vai su https://console.firebase.google.com → **Crea un progetto**.
2. Nome: `Rapportini Verde`. Annota l'**ID progetto** proposto sotto il nome
   (es. `rapportini-verde-1a2b3`): è quello che userai ovunque.
3. Google Analytics: **disattivalo** (non serve).
4. Attendi la creazione → **Continua**.

Imposta le variabili nel terminale (sostituisci i valori):
```powershell
$PROJECT = "green-sheets-1a2b3"
$REGION  = "europe-west1"
$REPO    = "gzattera87/green-sheets"
gcloud config set project $PROJECT
$PROJECT_NUMBER = gcloud projects describe $PROJECT --format="value(projectNumber)"
$PROJECT_NUMBER
```

## 2. Fatturazione e budget (piano Blaze)

1. Console Firebase → in basso a sinistra **Spark / Esegui l'upgrade** → **Blaze**
   → scegli l'account di fatturazione esistente (lo stesso di gestione-casa va bene).
2. Durante l'upgrade Firebase propone un avviso di budget: imposta **1 €**.
   In alternativa: https://console.cloud.google.com/billing → **Budget e avvisi** →
   **Crea budget** → ambito solo il progetto `Rapportini Verde`, importo 1 €,
   soglie 50% e 100%, email agli amministratori di fatturazione.

> Il budget avvisa, non blocca la spesa. A limitare davvero i costi ci pensano
> `max-instances=2` su Cloud Run e le quote giornaliere sulle API Maps (più avanti).

## 3. Authentication

1. Console Firebase → **Build › Authentication** → **Inizia**.
2. Scheda **Metodo di accesso**:
   - **Google** → Attiva → email di assistenza: la tua → Salva.
   - **Email/password** → Attiva solo il primo interruttore
     (lascia disattivato "Link via email") → Salva.
3. Scheda **Modelli** → icona matita/lingua → **Lingua del modello: Italiano**
   (verifica email e reimpostazione password arriveranno in italiano).
4. Scheda **Impostazioni › Domini autorizzati**: `localhost`,
   `<PROJECT>.firebaseapp.com` e `<PROJECT>.web.app` sono già presenti.
   Aggiungerai qui un eventuale dominio personalizzato.

> Non accettare l'eventuale proposta di upgrade a "Identity Platform": non serve.

## 4. Registra l'app web e copia la configurazione

1. Console Firebase → ⚙️ **Impostazioni progetto** → **Generali** → **Le tue app** → icona **</>**.
2. Nickname `rapportini-web`, spunta **Configura anche Firebase Hosting** → **Registra app**.
3. Copia l'oggetto `firebaseConfig` (apiKey, authDomain, projectId, appId…) in
   `frontend/src/environments/environment.ts` e `environment.prod.ts`.
   Questi valori non sono segreti: identificano il progetto, la protezione la fanno
   Auth e il backend.

## 5. Firebase Hosting

Dalla cartella `frontend` del repo (dopo aver creato l'app Ionic):
```powershell
cd frontend
firebase use --add $PROJECT        # alias: default
firebase init hosting
```
Risposte: progetto esistente → il tuo; cartella pubblica **`www`**; app a pagina
singola **Sì**; deploy automatici con GitHub **No** (usiamo il nostro workflow);
non sovrascrivere `www/index.html`.

Test manuale del primo deploy (facoltativo):
```powershell
npm run build -- --configuration production
firebase deploy --only hosting
```
L'app sarà su `https://<PROJECT>.web.app`.

## 6. Abilita le API Google Cloud

```powershell
gcloud services enable `
  run.googleapis.com `
  artifactregistry.googleapis.com `
  secretmanager.googleapis.com `
  iamcredentials.googleapis.com `
  sts.googleapis.com `
  firebasehosting.googleapis.com `
  billingbudgets.googleapis.com
```
Più avanti, nelle rispettive change: `geocoding-backend.googleapis.com` e
`routes.googleapis.com` (add-clienti), `cloudscheduler.googleapis.com` e
`fcm.googleapis.com` (add-promemoria).

## 7. Artifact Registry (immagini Docker del backend)

```powershell
gcloud artifacts repositories create rapportini `
  --repository-format=docker --location=$REGION `
  --description="Immagini backend Rapportini"
```
Pulizia automatica delle immagini vecchie (resta nei 0,5 GB gratuiti): console →
Artifact Registry → `rapportini` → **Criteri di pulizia** → "Mantieni le 5 versioni più recenti".

## 8. Service account

Due account con compiti separati:

| Account | Serve a | Ruoli |
|---|---|---|
| `rapportini-api` | identità del backend su Cloud Run | Secret Manager Secret Accessor (sul segreto) |
| `rapportini-deploy` | usato da GitHub Actions per il deploy | Cloud Run Admin, Artifact Registry Writer, Firebase Hosting Admin, Service Usage Consumer, Service Account User su `rapportini-api` |

```powershell
gcloud iam service-accounts create rapportini-api    --display-name="Rapportini API (runtime)"
gcloud iam service-accounts create rapportini-deploy --display-name="Rapportini deploy (GitHub)"

$SA_API    = "rapportini-api@$PROJECT.iam.gserviceaccount.com"
$SA_DEPLOY = "rapportini-deploy@$PROJECT.iam.gserviceaccount.com"

foreach ($role in "roles/run.admin","roles/artifactregistry.writer","roles/firebasehosting.admin","roles/serviceusage.serviceUsageConsumer") {
  gcloud projects add-iam-policy-binding $PROJECT --member="serviceAccount:$SA_DEPLOY" --role=$role --condition=None
}

# il deploy può "assegnare" l'identità rapportini-api al servizio Cloud Run
gcloud iam service-accounts add-iam-policy-binding $SA_API `
  --member="serviceAccount:$SA_DEPLOY" --role="roles/iam.serviceAccountUser"
```
Nessuna chiave JSON da scaricare: GitHub si autentica con Workload Identity (passo 9).

## 9. Workload Identity Federation (GitHub → GCP senza chiavi)

```powershell
gcloud iam workload-identity-pools create github `
  --location=global --display-name="GitHub Actions"

gcloud iam workload-identity-pools providers create-oidc github `
  --location=global --workload-identity-pool=github `
  --display-name="GitHub" `
  --issuer-uri="https://token.actions.githubusercontent.com" `
  --attribute-mapping="google.subject=assertion.sub,attribute.repository=assertion.repository" `
  --attribute-condition="assertion.repository=='$REPO'"

gcloud iam service-accounts add-iam-policy-binding $SA_DEPLOY `
  --role="roles/iam.workloadIdentityUser" `
  --member="principalSet://iam.googleapis.com/projects/$PROJECT_NUMBER/locations/global/workloadIdentityPools/github/attribute.repository/$REPO"

# valore da mettere nel segreto GitHub GCP_WORKLOAD_IDENTITY_PROVIDER
"projects/$PROJECT_NUMBER/locations/global/workloadIdentityPools/github/providers/github"
```
La condizione fa sì che solo il tuo repository possa usare il service account.

## 10. Database Neon e segreto

1. https://console.neon.tech → **New project** `green-sheets`, regione **AWS Europe (Frankfurt)**
   (già creato: ID `old-flower-65208935`, branch `production` e `dev`, database `neondb`, ruolo `neondb_owner`).
2. **Connect** → copia due connection string in formato .NET/Npgsql:
   - **pooled** (host con `-pooler`) → per Cloud Run;
   - **diretta** (senza `-pooler`) → per le migrations in pipeline.
3. Salva la pooled in Secret Manager senza lasciarla in file o cronologia:
```powershell
$cs = Read-Host "Connection string pooled" -AsSecureString
$plain = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($cs))
$tmp = New-TemporaryFile
Set-Content -Path $tmp -Value $plain -NoNewline
gcloud secrets create rapportini-db-pooled --replication-policy=user-managed --locations=$REGION --data-file=$tmp
Remove-Item $tmp; Remove-Variable plain, cs

gcloud secrets add-iam-policy-binding rapportini-db-pooled `
  --member="serviceAccount:$SA_API" --role="roles/secretmanager.secretAccessor"
```

## 11. URL dell'API (noto in anticipo)

Il servizio Cloud Run si chiamerà `rapportini-api`; l'URL sarà:
```powershell
"https://rapportini-api-$PROJECT_NUMBER.$REGION.run.app"
```
Dopo il primo deploy, l'URL canonico è quello restituito da Cloud Run (per questo progetto
`https://rapportini-api-qr7w665gjq-ew.a.run.app`, quello in `environment.prod.ts`):
```powershell
gcloud run services describe rapportini-api --region $REGION --format="value(status.url)"
```
Mettilo in `environment.prod.ts` (`apiUrl`). Le origini CORS da passare al
backend sono `https://<PROJECT>.web.app` e `https://<PROJECT>.firebaseapp.com`.

## 12. GitHub: variabili e segreti

Repository → **Settings › Secrets and variables › Actions**.

Nomi allineati ai workflow in `.github/workflows/`.

**Variables**
| Nome | Valore |
|---|---|
| `GCP_PROJECT_ID` | `green-sheets-ef2ac` |
| `FIREBASE_PROJECT_ID` | `green-sheets-ef2ac` |
| `GCP_WORKLOAD_IDENTITY_PROVIDER` | output del passo 9 |
| `GCP_SERVICE_ACCOUNT` | `rapportini-deploy@green-sheets-ef2ac.iam.gserviceaccount.com` |
| `CORS_ORIGINS` | `https://green-sheets-ef2ac.web.app` |

**Secrets**
| Nome | Valore |
|---|---|
| `NEON_DIRECT_CONNECTION` | connection string **diretta** di Neon (formato Npgsql) |

**Secret Manager** (letti da Cloud Run tramite `--set-secrets`, accessibili a `rapportini-api`)
| Nome | Valore |
|---|---|
| `rapportini-db-pooled` | connection string **pooled** di Neon (formato Npgsql) |
| `rapportini-bootstrap-email` | email di Stefano (primo amministratore e gestore della piattaforma) |
| `rapportini-maps-key` | chiave API Google Maps **di produzione** (passo 12-ter) |

## 12-bis. Promemoria: FCM e Cloud Scheduler (change `add-promemoria`)

Le variabili `$PROJECT`, `$REGION`, `$SA_API` sono quelle dei passi 1 e 8.

1. **API**:
   ```powershell
   gcloud services enable fcm.googleapis.com cloudscheduler.googleapis.com
   ```
2. **Chiave VAPID** (notifiche web): console Firebase → ⚙️ Impostazioni progetto →
   **Cloud Messaging** → **Certificati push web** → **Genera coppia di chiavi**. Copia la chiave
   pubblica in `vapidKey` di `frontend/src/environments/environment.prod.ts` (non è un segreto).
3. **Il backend invia con FCM** usando il proprio service account:
   ```powershell
   gcloud projects add-iam-policy-binding $PROJECT `
     --member="serviceAccount:$SA_API" --role="roles/firebasecloudmessaging.admin" --condition=None
   ```
4. **Service account `scheduler-invoker`** (task 2.1), con il ruolo Cloud Run Invoker sul servizio:
   ```powershell
   gcloud iam service-accounts create scheduler-invoker --display-name="Cloud Scheduler → Rapportini API"
   $SA_SCHED = "scheduler-invoker@$PROJECT.iam.gserviceaccount.com"
   gcloud run services add-iam-policy-binding rapportini-api --region $REGION `
     --member="serviceAccount:$SA_SCHED" --role="roles/run.invoker"
   ```
   Il servizio resta `--allow-unauthenticated` (lo chiama la PWA): il ruolo serve se un giorno lo
   si rende privato. La protezione di `/internal/*` la fa il backend, che accetta solo token OIDC
   di Google con audience = URL del servizio ed email = `$SA_SCHED`.
5. **Job Cloud Scheduler** (task 2.2), fuso `Europe/Rome`:
   ```powershell
   $API_URL = gcloud run services describe rapportini-api --region $REGION --format="value(status.url)"

   # Ogni 15 minuti nei giorni feriali: il backend invia solo dopo l'orario di ogni azienda, una volta al giorno.
   gcloud scheduler jobs create http promemoria --location=$REGION `
     --schedule="*/15 * * * 1-5" --time-zone="Europe/Rome" `
     --uri="$API_URL/internal/promemoria/esegui" --http-method=POST `
     --oidc-service-account-email=$SA_SCHED --oidc-token-audience=$API_URL `
     --attempt-deadline=120s

   # Giorno 3 di ogni mese alle 9:00: mese precedente non ancora chiuso.
   gcloud scheduler jobs create http chiusura-mese --location=$REGION `
     --schedule="0 9 3 * *" --time-zone="Europe/Rome" `
     --uri="$API_URL/internal/promemoria/chiusura-mese" --http-method=POST `
     --oidc-service-account-email=$SA_SCHED --oidc-token-audience=$API_URL `
     --attempt-deadline=120s
   ```
   Cloud Scheduler ha 3 job gratuiti per account di fatturazione: questi due restano nella soglia
   (verifica la pagina prezzi se l'account di fatturazione ne ha già altri).
6. **Configurazione del backend**: il workflow di deploy passa `Scheduler__Audience` (URL del
   servizio) e `Scheduler__ServiceAccount` (`scheduler-invoker@<PROJECT>.iam.gserviceaccount.com`).
   Senza questi valori gli endpoint interni rispondono sempre 401.
7. **Prova**: `gcloud scheduler jobs run promemoria --location=$REGION`, poi nei log di Cloud Run la
   richiesta `POST /internal/promemoria/esegui` deve risultare 200.

## 12-ter. Distanze: chiave Google Maps (change `add-clienti`)

Il backend calcola i km sede → cliente con la **Geocoding API** (indirizzo → coordinate) e la
**Routes API** (distanza stradale). Legge il fornitore da `Geo:Provider` (`Google`, `OpenRouteService`,
`Fake`) e la chiave da `Google:MapsApiKey`. In `appsettings.Development.json` il fornitore è `Fake`
(distanze deterministiche): in locale la chiave serve solo per provare le distanze reali.

1. **API**:
   ```powershell
   gcloud services enable geocoding-backend.googleapis.com routes.googleapis.com
   ```
2. **Due chiavi**, una per sviluppo e una per produzione (si revoca quella di sviluppo senza
   toccare la produzione): console → **API e servizi › Credenziali › Crea credenziali › Chiave API**,
   nomi `rapportini-maps-dev` e `rapportini-maps-prod`. Per ciascuna:
   - **Limitazioni API → Limita chiave**: solo *Geocoding API* e *Routes API*;
   - **Limitazioni applicazione → Nessuna**: Cloud Run non ha un IP di uscita fisso (servirebbe
     Cloud NAT); la chiave resta solo lato server.
3. **Quote**: **API e servizi › Geocoding API / Routes API › Quote** → limite giornaliero di
   richieste (es. 300/giorno per API), oltre al budget alert del passo 2.
4. **Sviluppo locale** (User Secrets, fuori dal repository; mai la chiave in `appsettings*.json`):
   ```powershell
   cd backend\src\Rapportini.Api
   dotnet user-secrets set "Google:MapsApiKey" "<chiave-dev>"
   dotnet user-secrets set "Geo:Provider" "Google"     # i segreti prevalgono su appsettings.Development.json
   dotnet user-secrets list
   dotnet user-secrets remove "Geo:Provider"           # per tornare al Fake
   ```
5. **Produzione** (Secret Manager, letto da Cloud Run come `Google__MapsApiKey`):
   ```powershell
   $k = Read-Host "Chiave Maps prod" -AsSecureString
   $plain = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($k))
   $tmp = New-TemporaryFile
   Set-Content -Path $tmp -Value $plain -NoNewline
   gcloud secrets create rapportini-maps-key --replication-policy=user-managed --locations=$REGION --data-file=$tmp
   Remove-Item $tmp; Remove-Variable plain, k

   gcloud secrets add-iam-policy-binding rapportini-maps-key `
     --member="serviceAccount:$SA_API" --role="roles/secretmanager.secretAccessor"
   ```
   Il workflow `backend.yml` passa già `Google__MapsApiKey=rapportini-maps-key:latest` in
   `--set-secrets`; `Geo:Provider` è `Google` di default in `appsettings.json`. **Il segreto va
   creato prima del deploy**, altrimenti `gcloud run deploy` fallisce.
   Rotazione: `gcloud secrets versions add rapportini-maps-key --data-file=<file>` e nuovo deploy.
6. **Prova**: imposta la sede in *Impostazioni*, poi *Ricalcola* le distanze: lo stato deve
   passare a *Calcolata*. Se resta in errore, nei log di Cloud Run cerca
   `Geocoding API: stato REQUEST_DENIED` (API non abilitata o non consentita dalla chiave);
   un 403 dalla Routes API ha di solito la stessa causa. Uso: **Google Maps Platform › Metriche**.

## 12-quater. Calendario dei dipendenti (change `add-planner`)

Ogni dipendente si iscrive al proprio feed `GET /calendario/<token>.ics`, servito da Cloud Run senza
login: il segreto è nel link. Non servono API Google, chiavi o costi.

- Il backend compone il link da `Calendario:UrlBase`; il workflow `backend.yml` passa
  `Calendario__UrlBase` con l'URL del servizio Cloud Run. Se manca (primo deploy in assoluto) usa
  schema e host della richiesta: dietro Cloud Run il link uscirebbe in `http`, quindi dopo il primo
  deploy rilancia il workflow.
- Cambiando l'URL pubblico dell'API i calendari già iscritti smettono di aggiornarsi: i dipendenti
  devono iscriversi di nuovo dal proprio profilo.
- **Prova**: nell'app apri *Collega al calendario*, copia il link e aprilo nel browser: deve scaricare
  un file che inizia con `BEGIN:VCALENDAR`.

## 13. Verifica finale

- [ ] `firebase projects:list` mostra il progetto; `gcloud config get project` è lo stesso ID
- [ ] Authentication: Google ed Email/password attivi, modelli in italiano
- [ ] `gcloud services list --enabled` contiene run, artifactregistry, secretmanager, iamcredentials, sts
- [ ] `gcloud artifacts repositories list --location=$REGION` mostra `rapportini`
- [ ] `gcloud iam workload-identity-pools providers describe github --workload-identity-pool=github --location=global` mostra la condizione sul tuo repo
- [ ] `gcloud secrets versions access latest --secret=rapportini-db-pooled` restituisce la stringa (poi chiudi il terminale)
- [ ] Budget da 1 € visibile in Fatturazione
- [ ] Variabili e segreti GitHub inseriti
- [ ] Primo push su `main`: i due workflow terminano in verde, `https://<PROJECT>.web.app` carica il login,
      `https://rapportini-api-<NUMBER>.europe-west1.run.app/health` risponde 200

Dopo il primo accesso con l'email di bootstrap: rinomina "La mia azienda" in
Impostazioni e crea i dipendenti con le loro email.
