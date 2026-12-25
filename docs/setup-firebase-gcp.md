# Allestimenti — configurazione di Firebase, GCP, Neon e R2, passo passo

Copre i task 1.2–1.5 e 5.x della change `setup-da-green-sheets`.

**Scelta: un solo progetto.** Un progetto Firebase *è* un progetto Google Cloud:
Auth, Hosting, Cloud Run, Artifact Registry e Secret Manager stanno tutti nello stesso
progetto. Il progetto passa al piano Blaze (a consumo), ma con questi volumi si resta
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
4. Il repository GitHub è `gzattera87/van-management`.

---

## 1. Crea il progetto Firebase

1. Vai su https://console.firebase.google.com → **Crea un progetto**.
2. Nome: `van-management` (già creato: ID `van-management-4a492`). Annota l'**ID progetto** proposto sotto il nome
   : è quello che userai ovunque.
3. Google Analytics: **disattivalo** (non serve).
4. Attendi la creazione → **Continua**.

Imposta le variabili nel terminale (sostituisci i valori):
```powershell
$PROJECT = "van-management-4a492"
$REGION  = "europe-west1"
$REPO    = "gzattera87/van-management"
gcloud config set project $PROJECT
$PROJECT_NUMBER = gcloud projects describe $PROJECT --format="value(projectNumber)"
$PROJECT_NUMBER
```

## 2. Fatturazione e budget (piano Blaze)

1. Console Firebase → in basso a sinistra **Spark / Esegui l'upgrade** → **Blaze**
   → scegli l'account di fatturazione: di Mattia (soglie gratuite proprie) oppure condiviso (task 1.3).
2. Durante l'upgrade Firebase propone un avviso di budget: imposta **1 €**.
   In alternativa: https://console.cloud.google.com/billing → **Budget e avvisi** →
   **Crea budget** → ambito solo il progetto `van-management`, importo 1 €,
   soglie 50% e 100%, email agli amministratori di fatturazione.

> Il budget avvisa, non blocca la spesa. A limitare davvero i costi ci pensano
> `max-instances=2` su Cloud Run.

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
2. Nickname `van-management-web`, spunta **Configura anche Firebase Hosting** → **Registra app**.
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
  billingbudgets.googleapis.com `
  fcm.googleapis.com `
  fcmregistrations.googleapis.com `
  cloudscheduler.googleapis.com
```

## 7. Artifact Registry (immagini Docker del backend)

```powershell
gcloud artifacts repositories create van-management `
  --repository-format=docker --location=$REGION `
  --description="Immagini backend van-management"
```
Pulizia automatica delle immagini vecchie (resta nei 0,5 GB gratuiti): console →
Artifact Registry → `van-management` → **Criteri di pulizia** → "Mantieni le 5 versioni più recenti".

## 8. Service account

Due account con compiti separati:

| Account | Serve a | Ruoli |
|---|---|---|
| `van-management-api` | identità del backend su Cloud Run | Secret Manager Secret Accessor (sul segreto) |
| `van-management-deploy` | usato da GitHub Actions per il deploy | Cloud Run Admin, Artifact Registry Writer, Firebase Hosting Admin, Service Usage Consumer, Service Account User su `van-management-api` |

```powershell
gcloud iam service-accounts create van-management-api    --display-name="van-management API (runtime)"
gcloud iam service-accounts create van-management-deploy --display-name="van-management deploy (GitHub)"

$SA_API    = "van-management-api@$PROJECT.iam.gserviceaccount.com"
$SA_DEPLOY = "van-management-deploy@$PROJECT.iam.gserviceaccount.com"

foreach ($role in "roles/run.admin","roles/artifactregistry.writer","roles/firebasehosting.admin","roles/serviceusage.serviceUsageConsumer") {
  gcloud projects add-iam-policy-binding $PROJECT --member="serviceAccount:$SA_DEPLOY" --role=$role --condition=None
}

# il deploy può "assegnare" l'identità van-management-api al servizio Cloud Run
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

1. https://console.neon.tech → **New project** `allestimenti`, regione **AWS Europe (Frankfurt)**,
   con i branch `production` e `dev`.
2. **Connect** → copia due connection string in formato .NET/Npgsql:
   - **pooled** (host con `-pooler`) → per Cloud Run;
   - **diretta** (senza `-pooler`) → per le migrations in pipeline.
3. Salva la pooled in Secret Manager senza lasciarla in file o cronologia:
```powershell
$cs = Read-Host "Connection string pooled" -AsSecureString
$plain = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($cs))
$tmp = New-TemporaryFile
Set-Content -Path $tmp -Value $plain -NoNewline
gcloud secrets create van-management-db-pooled --replication-policy=user-managed --locations=$REGION --data-file=$tmp
Remove-Item $tmp; Remove-Variable plain, cs

gcloud secrets add-iam-policy-binding van-management-db-pooled `
  --member="serviceAccount:$SA_API" --role="roles/secretmanager.secretAccessor"
```

## 11. URL dell'API (noto in anticipo)

Il servizio Cloud Run si chiamerà `van-management-api`; l'URL sarà:
```powershell
"https://van-management-api-$PROJECT_NUMBER.$REGION.run.app"
```
Dopo il primo deploy, l'URL canonico è quello restituito da Cloud Run:
```powershell
gcloud run services describe van-management-api --region $REGION --format="value(status.url)"
```
Mettilo in `apiBase` di `frontend/src/environments/environment.prod.ts`. Le origini CORS da passare al
backend sono `https://<PROJECT>.web.app` e `https://<PROJECT>.firebaseapp.com`.

## 12. GitHub: variabili e segreti

Repository → **Settings › Secrets and variables › Actions**.

Nomi allineati ai workflow in `.github/workflows/`.

**Variables**
| Nome | Valore |
|---|---|
| `GCP_PROJECT_ID` | `van-management-4a492` |
| `FIREBASE_PROJECT_ID` | `van-management-4a492` |
| `GCP_WORKLOAD_IDENTITY_PROVIDER` | output del passo 9 |
| `GCP_SERVICE_ACCOUNT` | `van-management-deploy@van-management-4a492.iam.gserviceaccount.com` |
| `CORS_ORIGINS` | `https://van-management-4a492.web.app` |
| `R2_ENDPOINT` | `https://<ACCOUNT_ID>.eu.r2.cloudflarestorage.com` (passo 12-bis) |
| `R2_BUCKET` | nome del bucket (passo 12-bis) |

**Secrets**
| Nome | Valore |
|---|---|
| `NEON_DIRECT_CONNECTION` | connection string **diretta** di Neon, formato Npgsql (migrations) |
| `BACKUP_DATABASE_URL` | connection string **diretta** di Neon, formato `postgresql://…` (backup) |
| `R2_BACKUP_ACCESS_KEY_ID` | chiave del token R2 per il backup |
| `R2_BACKUP_SECRET_ACCESS_KEY` | segreto del token R2 per il backup |

**Secret Manager** (letti da Cloud Run tramite `--set-secrets`, accessibili a `van-management-api`)
| Nome | Valore |
|---|---|
| `van-management-db-pooled` | connection string **pooled** di Neon (formato Npgsql) |
| `van-management-bootstrap-email` | email del primo amministratore e gestore della piattaforma |
| `van-management-r2-access-key-id` | chiave del token R2 per l'app |
| `van-management-r2-secret-access-key` | segreto del token R2 per l'app |
| `van-management-chiave-posta` | chiave di 32 byte in base64 che cifra le password di posta (sotto) |

**Chiave di cifratura della posta.** Va creata **prima** del merge che la usa, o il deploy fallisce. Si genera e si
carica senza mostrarla:
```powershell
$byte = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($byte)
$tmp = New-TemporaryFile
Set-Content -Path $tmp -Value ([Convert]::ToBase64String($byte)) -NoNewline -Encoding ascii
gcloud secrets create van-management-chiave-posta --replication-policy=user-managed --locations=$REGION --data-file=$($tmp.FullName)
Remove-Item $tmp; Remove-Variable byte

gcloud secrets add-iam-policy-binding van-management-chiave-posta `
  --member="serviceAccount:$SA_API" --role="roles/secretmanager.secretAccessor"
```
Se la chiave si perde o si cambia, le aziende devono reinserire la password di posta nelle Impostazioni.
In locale la chiave sta negli user-secrets del progetto API:
`dotnet user-secrets set Posta:ChiaveCifratura <32 byte in base64> --project backend/src/Allestimenti.Api`.

Gli altri segreti di R2 e l’email di bootstrap si creano come quello del passo 10, con lo stesso permesso a `van-management-api`.

## 12-bis. Archivio e backup: Cloudflare R2

1. Console Cloudflare → **R2** → **Create bucket**, giurisdizione **European Union**. Il bucket resta privato
   (nessun accesso pubblico, nessun dominio collegato).
2. **Manage R2 API Tokens** → token con permesso *Object Read & Write* limitato a quel bucket. Meglio due token,
   uno per l'app e uno per il backup, così si revocano separatamente.
3. Bucket → **Settings → Object lifecycle rules**:
   - prefisso `backup/giornalieri/` → elimina dopo **30 giorni**;
   - prefisso `backup/mensili/` → elimina dopo **365 giorni**.
4. Dopo aver inserito variabili e segreti, avvia a mano il workflow **Backup** (scheda *Actions*) e controlla che
   la pagina *Impostazioni* dell'app mostri la data della copia. Poi fai la prova di ripristino di
   [ripristino.md](ripristino.md).

## 12-ter. Notifiche e promemoria (Cloud Messaging e Cloud Scheduler)

Le API si abilitano al passo 6.

**Chiave Web Push (VAPID).** Si genera solo dalla console: Firebase → **Impostazioni progetto** → **Cloud Messaging** →
*Certificati push web* → **Genera coppia di chiavi**. La chiave è pubblica: va in `vapidKey` di
`frontend/src/environments/environment.prod.ts` e `environment.ts`. Finché è vuota l'app non propone le notifiche.

**Permesso di invio** per il backend:

```powershell
gcloud projects add-iam-policy-binding $PROJECT `
  --member="serviceAccount:van-management-api@$PROJECT.iam.gserviceaccount.com" `
  --role="roles/firebasecloudmessaging.admin" --condition=None
```

**Account dello Scheduler.** Non ha ruoli: serve solo a firmare il token che l'API riconosce.

```powershell
gcloud iam service-accounts create van-management-scheduler --display-name="van-management Scheduler"
```

**Job**, da creare dopo il primo deploy che contiene gli endpoint. L'audience deve coincidere con `API_URL` di
`.github/workflows/backend.yml`.

```powershell
$API = "https://van-management-api-$PROJECT_NUMBER.$REGION.run.app"
$SA_SCHEDULER = "van-management-scheduler@$PROJECT.iam.gserviceaccount.com"

# Promemoria delle ore: ogni 30 minuti, solo tra le 8 e le 19 dei giorni feriali (fuori orario Neon resta sospeso).
gcloud scheduler jobs create http van-management-promemoria --location=$REGION `
  --schedule="*/30 8-19 * * 1-5" --time-zone="Europe/Rome" `
  --uri="$API/internal/promemoria/esegui" --http-method=POST `
  --oidc-service-account-email=$SA_SCHEDULER --oidc-token-audience=$API

# Mese precedente non chiuso: il giorno 3, anche se cade nel fine settimana.
gcloud scheduler jobs create http van-management-chiusura-mese --location=$REGION `
  --schedule="0 9 3 * *" --time-zone="Europe/Rome" `
  --uri="$API/internal/promemoria/chiusura-mese" --http-method=POST `
  --oidc-service-account-email=$SA_SCHEDULER --oidc-token-audience=$API
```

Prova: `gcloud scheduler jobs run van-management-promemoria --location=$REGION`, poi nei log di Cloud Run la
richiesta deve risultare 200 (401: audience o account non coincidono).

## 13. Verifica finale

- [x] `firebase projects:list` mostra il progetto; `gcloud config get project` è lo stesso ID
- [x] Authentication: Google ed Email/password attivi, modelli in italiano
- [x] `gcloud services list --enabled` contiene run, artifactregistry, secretmanager, iamcredentials, sts
- [x] `gcloud artifacts repositories list --location=$REGION` mostra `van-management`
- [x] `gcloud iam workload-identity-pools providers describe github --workload-identity-pool=github --location=global` mostra la condizione sul tuo repo
- [x] `gcloud secrets versions access latest --secret=van-management-db-pooled` restituisce la stringa **in formato Npgsql** (`Host=…`, non `postgresql://…`; poi chiudi il terminale)
- [x] Budget da 1 € visibile in Fatturazione
- [x] Artifact Registry: criterio di pulizia "Mantieni le 5 versioni più recenti" (passo 7)
- [ ] Neon: branch `production` e `dev` presenti (passo 10)
- [x] Secret Manager: `van-management-bootstrap-email`, `van-management-r2-access-key-id`, `van-management-r2-secret-access-key`, accessibili a `van-management-api`
- [x] R2: bucket in giurisdizione UE, token e regole di scadenza (passo 12-bis)
- [x] Variabili GitHub inserite
  - [x] `GCP_PROJECT_ID`, `FIREBASE_PROJECT_ID`, `GCP_WORKLOAD_IDENTITY_PROVIDER`, `GCP_SERVICE_ACCOUNT`, `CORS_ORIGINS`
  - [x] `R2_ENDPOINT`, `R2_BUCKET`
- [x] Segreti GitHub: `NEON_DIRECT_CONNECTION`, `BACKUP_DATABASE_URL`, `R2_BACKUP_ACCESS_KEY_ID`, `R2_BACKUP_SECRET_ACCESS_KEY`
- [ ] Primo push su `main`: i due workflow terminano in verde, `https://<PROJECT>.web.app` carica il login,
      `https://van-management-api-<NUMBER>.europe-west1.run.app/health` risponde 200

Dopo il primo accesso con l'email di bootstrap: rinomina "La mia azienda" in
Impostazioni e crea i dipendenti con le loro email.
