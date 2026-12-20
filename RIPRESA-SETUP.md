# Ripresa del setup — stato al 2026-12-20

Setup archiviato in `openspec/changes/archive/2026-12-20-setup-da-green-sheets/`.
Guida completa: `docs/setup-firebase-gcp.md`. Procedura di ripristino: `docs/ripristino.md`.
Comandi per **PowerShell**. Repository: `gzattera87/van-management`. Branch: `main` (unico rimasto).

## Dati del progetto (non segreti)

| Voce | Valore |
|---|---|
| ID progetto Firebase/GCP | `van-management-4a492` (numero `226008531774`) |
| Regione | `europe-west1` |
| Account fatturazione | `01D0F3-5D00DC-0656FB` |
| Artifact Registry | `van-management` |
| Service account runtime | `van-management-api@van-management-4a492.iam.gserviceaccount.com` |
| Service account deploy | `van-management-deploy@van-management-4a492.iam.gserviceaccount.com` |
| Workload Identity provider | `projects/226008531774/locations/global/workloadIdentityPools/github/providers/github` |
| API (Cloud Run `van-management-api`) | `https://van-management-api-226008531774.europe-west1.run.app` |
| Hosting | `https://van-management-4a492.web.app` |
| Bucket R2 | `van-management-archivio` (giurisdizione UE) |

## Attenzione: l'app usa il branch Neon `dev`

Verificato il 2026-12-20: il segreto `van-management-db-pooled` punta all'host del branch `dev`, e i dati
(e quindi i backup) vengono da lì. Il branch `production` non ha tabelle. Da decidere **prima di inserire
dati reali**:

- [ ] Spostare l'app su `production`: portare lì i dati e aggiornare `van-management-db-pooled`,
      `NEON_DIRECT_CONNECTION` e `BACKUP_DATABASE_URL`, poi ridistribuire. Oppure tenere `dev` come
      database di produzione e annotarlo qui.

## Verificato il 2026-12-20

- `<API>/health` e il sito rispondono 200; `apiBase` in `environment.prod.ts` punta all'API.
- Secret Manager contiene `van-management-db-pooled`, `van-management-bootstrap-email`,
  `van-management-r2-access-key-id`, `van-management-r2-secret-access-key`.
- GitHub ha i segreti `NEON_DIRECT_CONNECTION`, `BACKUP_DATABASE_URL`, `R2_BACKUP_ACCESS_KEY_ID`,
  `R2_BACKUP_SECRET_ACCESS_KEY` e le variabili GCP, Firebase, CORS e R2.
- Pulizia fatta: il segreto `FIREBASE_SERVICE_ACCOUNT_...` e il service account `github-action-...`
  non esistono più.

## Da fare

### 1. Backup e ripristino
Backup riuscito il 2026-12-20 alle 18:18 UTC (125615 byte, `backup/giornalieri/`).
Ripristino provato lo stesso giorno sul branch Neon `test_restore`, database `ripristino`: righe di tutte le
tabelle uguali a quelle di `dev` (task 5.3, annotato in `docs/ripristino.md`).

- [ ] Controllare la data dell'ultimo backup nella pagina Impostazioni.
- [ ] Facoltativo: passo 5 della procedura (API e controllo a video sui dati ripristinati).
- [ ] Eliminare il branch `test_restore` quando non serve più (contiene una copia dei dati).

### 2. Controlli a mano (non verificabili da qui)
- [ ] Accesso con l'email di bootstrap, poi rinominare «La mia azienda» in Impostazioni e creare i dipendenti.
- [ ] Modelli email di Firebase Authentication in italiano.
- [ ] Annotare di chi è l'account di fatturazione (il task 1.3 è spuntato, la scelta non è scritta).

## Per riprendere

Ricaricami questo file e dimmi da quale punto ripartire. Posso eseguire io i comandi `gcloud` e `gh`
(sono già loggati su questo PC); per Neon c'è la CLI `neon`, già autenticata (progetto `late-fog-73596148`).
I valori segreti (connection string, chiavi R2) non vanno incollati in chat: si inseriscono con
`gh secret set` o `gcloud secrets create` al prompt.
