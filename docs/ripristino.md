# Ripristino del database da una copia notturna

Neon Free conserva solo 6 ore di storico: oltre, l'unica via è la copia su R2 fatta da
`.github/workflows/backup.yml`.

| Cartella nel bucket | Frequenza | Conservazione |
|---|---|---|
| `backup/giornalieri/` | ogni notte alle 02:17 UTC | 30 giorni |
| `backup/mensili/` | il primo del mese | 12 mesi |

## Cosa serve

- `pg_restore` e `psql` della stessa versione di `pg_dump` del workflow (18) o superiore.
- AWS CLI e un token R2 con lettura sul bucket.
- La connessione **diretta** (non pooled) al database di destinazione, formato `postgresql://...`.

## Procedura

1. Elenca le copie e scarica quella voluta:

   ```bash
   export AWS_ACCESS_KEY_ID=... AWS_SECRET_ACCESS_KEY=... AWS_DEFAULT_REGION=auto
   export ENDPOINT=https://<account>.eu.r2.cloudflarestorage.com BUCKET=<bucket>
   aws s3 ls "s3://$BUCKET/backup/giornalieri/" --endpoint-url "$ENDPOINT"
   aws s3 cp "s3://$BUCKET/backup/giornalieri/<file>.dump" copia.dump --endpoint-url "$ENDPOINT"
   ```

2. Crea la destinazione: in Neon un nuovo branch da `production` e dentro un database **vuoto**
   (SQL Editor del branch: `CREATE DATABASE ripristino;`). Non ripristinare mai sopra il database
   in uso.

3. Ripristina:

   ```bash
   export DESTINAZIONE="postgresql://<utente>:<password>@<host-del-branch>/ripristino?sslmode=require"
   pg_restore --no-owner --no-privileges --exit-on-error --dbname="$DESTINAZIONE" copia.dump
   ```

4. Controlla che i dati ci siano:

   ```bash
   psql "$DESTINAZIONE" -c 'SELECT "Id", "RagioneSociale" FROM "Aziende" ORDER BY 1;'
   psql "$DESTINAZIONE" -c 'SELECT count(*) FROM "Dipendenti";'
   psql "$DESTINAZIONE" -c 'SELECT max("MigrationId") FROM "__EFMigrationsHistory";'
   ```

5. Avvia l'API su quel database (in locale, dalla cartella `backend`) e confronta a video i dati
   con quelli attesi:

   ```bash
   ConnectionStrings__Allestimenti="Host=<host>;Database=ripristino;Username=<utente>;Password=<password>;SSL Mode=Require" \
     dotnet run --project src/Allestimenti.Api
   ```

6. Per rimettere in servizio i dati: aggiorna il segreto `van-management-db-pooled` in Secret Manager
   (e `NEON_DIRECT_CONNECTION`, `BACKUP_DATABASE_URL` su GitHub) con il database ripristinato e
   ridistribuisci il servizio Cloud Run.

## Prove eseguite

La procedura va provata su un branch Neon **prima di inserire dati reali**, e la prova va annotata qui.

| Data | Copia usata | Esito |
|---|---|---|
| 2026-12-20 | `allestimenti-2026-12-20T1818Z.dump` | Riuscita sul branch Neon `test_restore`, database `ripristino` (passi 1–4, con Docker). Righe di tutte le tabelle uguali al database di origine. Passo 5 (controllo a video con l'API) non eseguito. |
