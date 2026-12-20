## 1. Infrastruttura

- [x] 1.1 Copiare il repository con tag `origine-green-sheets` (design D1)
- [x] 1.2 Nuovo progetto Firebase/GCP seguendo `docs/setup-firebase-gcp.md`, con budget alert 1 €
- [x] 1.3 Decidere l'account di fatturazione Google: di Mattia (soglie gratuite proprie) o condiviso
- [x] 1.4 Nuovo progetto Neon, regione Francoforte, branch `production` e `dev`
- [x] 1.5 Bucket R2 privato in giurisdizione UE, token limitato al bucket, regole di ciclo di vita

## 2. Backend — pulizia

- [x] 2.1 Rinominare soluzione, progetti, namespace, DbContext, Dockerfile e workflow
- [x] 2.2 Eliminare Geo, Mezzo, Canoni, ReportClienti e relativi test
- [x] 2.3 Togliere le funzioni che tornano in seguito (design D2) e relativi test
- [x] 2.4 Eliminare le migration e generare `Iniziale`

## 3. Backend — adattamenti

- [x] 3.1 Ruolo `Ufficio`, policy `Gestione`, gruppo di rotte `/gestione`
- [x] 3.2 `CostoDipendente` con endpoint e funzione "costo in vigore alla data"
- [x] 3.3 Nuovi campi di `Azienda`
- [x] 3.4 Unità di misura sotto `/gestione`, unità iniziali aggiornate
- [x] 3.5 Motore di import con i soli tracciati dipendenti e unità di misura
- [x] 3.6 `IArchivioFile` con implementazione R2 e locale; lettura della data dell'ultimo backup
- [x] 3.7 Helper di paginazione, ordinamento e ricerca

## 4. Frontend

- [x] 4.1 Togliere le pagine rimosse; nuovo nome, icone, colori, manifest
- [x] 4.2 Menu laterale per l'area Gestione e pagina iniziale per ruolo
- [x] 4.3 Area Officina con pagina informativa vuota
- [x] 4.4 Componente `app-elenco` (tabella e schede)
- [x] 4.5 Componente `app-campo-ricerca` usabile da tastiera
- [x] 4.6 Dipendenti: ruolo Ufficio e storico del costo orario
- [x] 4.7 Impostazioni: dati fiscali, contatti, IBAN, data dell'ultimo backup

## 5. Backup

- [x] 5.1 Workflow pianificato `backup.yml` con verifica della dimensione del file
- [x] 5.2 Procedura di ripristino in `docs/ripristino.md`
- [ ] 5.3 Prova reale di ripristino su un branch Neon, con data annotata nel documento

## 6. Test

- [x] 6.1 Matrice dei permessi: tre ruoli per i tre gruppi di rotte
- [x] 6.2 Ufficio su `/admin/dipendenti` → 403
- [x] 6.3 Costo in vigore: prima, durante e dopo una decorrenza
- [x] 6.4 Isolamento tra aziende su dipendenti, costi e unità
- [x] 6.5 `app-campo-ricerca` e `app-elenco` da tastiera (Vitest)
- [x] 6.6 e2e: pagina iniziale e menu per ciascun ruolo
- [x] 6.7 Nessuna occorrenza di "Rapportini" o "green-sheets" nell'app
