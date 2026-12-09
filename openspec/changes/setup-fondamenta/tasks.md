## 1. Infrastruttura e account

- [ ] 1.1 Creare progetto Firebase (Auth con provider Google ed Email/Password, Hosting)
- [ ] 1.2 Collegare il progetto GCP, abilitare Cloud Run, Artifact Registry, Secret Manager; budget alert 1 €
- [ ] 1.3 Creare progetto Neon `green-sheets` (regione EU), database `neondb`, salvare connection string pooled e diretta
- [x ] 1.4 Creare repository GitHub monorepo con `/backend`, `/frontend`, `/openspec`
- [ ] 1.5 Workload Identity Federation per il deploy da GitHub (come gestione-casa)

## 2. Backend — base

- [x] 2.1 Creare soluzione e progetti Domain, Infrastructure, Api, Tests
- [x] 2.2 `RapportiniDbContext` con `UseIdentityByDefaultColumns`, colonne di audit automatiche
- [x] 2.3 Autenticazione JWT Bearer Firebase
- [x] 2.4 ProblemDetails globale, CORS per Firebase Hosting e localhost
- [x] 2.5 Endpoint `GET /health`

## 3. Backend — utenti, aziende, dipendenti

- [x] 3.1 Entità `Utente`, `Azienda`, `Dipendente`, enum `RuoloDipendente`
- [x] 3.2 Migration `Iniziale` (indici per azienda, UNIQUE (AziendaId, Id))
- [x] 3.3 Middleware utente: creazione, aggiornamento, collegamento dei dipendenti per email, cache 60 s
- [x] 3.4 Bootstrap della prima azienda e del Gestore della piattaforma
- [x] 3.5 `IAziendaCorrente`, `IDipendenteCorrente`, `MembroAziendaFilter` con cache e invalidazione
- [x] 3.6 `IDiAzienda`, global query filter generico, controllo AziendaId in SaveChanges
- [x] 3.7 Policy "Amministratore" e "GestorePiattaforma"; gruppi di rotte
- [x] 3.8 Punto di estensione `IDatiInizialiAzienda` (vuoto per ora)
- [x] 3.9 Endpoint `GET /api/v1/me`
- [x] 3.10 Endpoint piattaforma: elenco, creazione azienda con primo amministratore, disattiva/riattiva
- [x] 3.11 Dockerfile multi-stage con ReadyToRun

## 4. Frontend

- [x] 4.1 `ionic start` con Angular standalone, aggiungere `@angular/pwa`
- [x] 4.2 `AuthService` con Google ed email/password; pagine Login, Registrazione, Password dimenticata
- [x] 4.3 Pagina "Account non abilitato" (nessuna azienda in `/me`)
- [x] 4.4 `SessioneService`, `AziendaCorrenteService` con Preferences, selettore azienda condizionale
- [x] 4.5 Guard di autenticazione, `soloAmministratore`, `soloGestore`; interceptor Bearer
- [x] 4.6 Shell a schede costruita dal ruolo nell'azienda corrente (pagine vuote)
- [x] 4.7 Pagina Piattaforma: elenco aziende e creazione
- [x] 4.8 Manifest PWA: nome, icone, colori tema (verde)

## 5. Test

- [x] 5.1 401 senza token, 200 su /health; email non verificata → 403
- [x] 5.2 Primo accesso crea l'Utente e collega i dipendenti con la stessa email in più aziende
- [x] 5.3 Dipendente già collegato non viene ricollegato a un altro utente
- [x] 5.4 Bootstrap: crea azienda, amministratore e gestore solo se non esistono aziende
- [x] 5.5 Helper di test "due aziende" riusabile dalle change successive
- [x] 5.6 Utente non dipendente → 404; dipendente disattivato → 404; azienda disattivata → 404
- [x] 5.7 Query filter: entità di un'altra azienda non visibile; SaveChanges rifiuta AziendaId diversa
- [x] 5.8 Operatore su `/admin/*` → 403; ruoli diversi in due aziende
- [x] 5.9 Piattaforma: non gestore → 403; gestore senza ruolo nell'azienda → 404 sui dati
- [x] 5.10 e2e: schede diverse per Operatore e Amministratore; selettore visibile solo con più aziende

## 6. CI/CD

- [x] 6.1 Workflow backend: build, test, push immagine, deploy Cloud Run (europe-west1, min-instances 0, max 2)
- [x] 6.2 Applicazione migrations in pipeline (migration bundle, connection string diretta)
- [x] 6.3 Workflow frontend: build prod e deploy Firebase Hosting
