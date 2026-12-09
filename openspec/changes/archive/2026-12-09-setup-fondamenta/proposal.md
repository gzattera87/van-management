## Why

Serve la base su cui costruire tutto: soluzione .NET, app Ionic, database,
autenticazione, deploy gratuito e il controllo di **chi può fare cosa**.
Oggi l'app serve a una sola azienda (4-5 persone), ma in futuro potrebbe essere
offerta ad altre imprese del settore: la struttura **multi-azienda** va messa
adesso, perché introdurla dopo significherebbe migrare ogni tabella (stessa
lezione di gestione-casa con le abitazioni).

Gli operatori devono poter solo registrare il proprio lavoro; l'amministratore
deve vedere e gestire tutto della propria azienda. Non deve poter entrare chiunque
abbia un account Google: solo le persone censite come dipendenti di un'azienda.

## What Changes

- Soluzione backend (.NET 10 Minimal API, EF Core, Npgsql) con progetti
  `Rapportini.Api`, `Rapportini.Domain`, `Rapportini.Infrastructure`, `Rapportini.Tests`.
- App Ionic + Angular con PWA e shell a schede: per l'Operatore **Oggi** e
  **Storico**; per l'Amministratore anche **Mese**, **Anagrafiche** e
  **Impostazioni** (vuote: le riempiono le change successive).
- Accesso con Google oppure email/password (Firebase Authentication), email verificata.
- Entità `Utente` (account globale), `Azienda` (radice dei dati) e `Dipendente`
  (persona in un'azienda, con ruolo Amministratore/Operatore, collegata a un Utente).
- Collegamento per email: al primo accesso l'utente viene associato ai dipendenti
  con la sua email in tutte le aziende in cui è censito. Senza alcun dipendente
  attivo → "account non abilitato".
- Azienda corrente esplicita nella rotta `/api/v1/aziende/{aziendaId}/...`,
  verifica di appartenenza, filtro globale per `AziendaId`, FK composite.
- Selettore dell'azienda nell'app, visibile solo a chi ne ha più di una.
- Ruolo di piattaforma `GestorePiattaforma` (assegnato all'email di bootstrap):
  crea nuove aziende indicando l'email del primo amministratore.
- Primo avvio: l'email `Bootstrap:AdminEmail` crea la prima azienda e ne diventa
  Amministratore e Gestore della piattaforma.
- Dockerfile per Cloud Run, deploy PWA su Firebase Hosting, pipeline GitHub Actions.

## Capabilities

### New Capabilities

- `autenticazione`: accesso, account Utente, collegamento ai dipendenti, protezione delle API, sessione.
- `aziende`: aziende, azienda corrente, isolamento dei dati, creazione di nuove aziende.
- `ruoli-permessi`: ruoli Amministratore e Operatore nell'azienda e regole di visibilità.

### Modified Capabilities

Nessuna.

## Impact

- Monorepo: `/backend`, `/frontend`, `/openspec`.
- Servizi esterni: Firebase (Auth + Hosting), GCP (Cloud Run, Artifact Registry,
  Secret Manager), Neon (PostgreSQL).
- Tutte le change successive usano `AziendaId`, le rotte annidate sotto l'azienda,
  `IAziendaCorrente` e `IDipendenteCorrente`.
- Fuori ambito: fatturazione del servizio alle aziende, piani e limiti per azienda,
  personalizzazione grafica per azienda.
