# ruoli-permessi Specification

## Purpose
Ruoli Amministratore e Operatore per azienda, navigazione in base al ruolo e riservatezza di prezzi, costi e importi verso gli operatori.

## Requirements

### Requirement: Ruoli Amministratore e Operatore nell'azienda
Ogni Dipendente MUST avere esattamente un ruolo nella propria azienda:
Amministratore oppure Operatore. L'Amministratore SHALL avere accesso completo a
dati, anagrafiche, importi e funzioni di chiusura della sua azienda; l'Operatore
SHALL poter gestire solo i propri interventi. Lo stesso Utente MAY avere ruoli
diversi in aziende diverse.

#### Scenario: Endpoint amministrativo chiamato da un Operatore
- **WHEN** un Operatore chiama un endpoint sotto `/api/v1/aziende/{aziendaId}/admin/`
- **THEN** il sistema risponde 403

#### Scenario: Endpoint amministrativo chiamato da un Amministratore
- **WHEN** un Amministratore chiama un endpoint sotto `/api/v1/aziende/{aziendaId}/admin/` della propria azienda
- **THEN** il sistema esegue la richiesta

#### Scenario: Amministratore di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A chiama `/api/v1/aziende/{idB}/admin/...` dell'azienda B in cui non è dipendente
- **THEN** il sistema risponde 404

#### Scenario: Ruoli diversi in due aziende
- **WHEN** un utente è Amministratore in A e Operatore in B
- **THEN** le rotte admin di A rispondono, quelle di B rispondono 403

### Requirement: Navigazione in base al ruolo
L'app SHALL mostrare le schede in base al ruolo nell'azienda corrente.

#### Scenario: Schede dell'Operatore
- **WHEN** accede un Operatore
- **THEN** l'app mostra solo le schede "Oggi" e "Storico" e il menu con "Esci"

#### Scenario: Schede dell'Amministratore
- **WHEN** accede un Amministratore con RegistraOre = true
- **THEN** l'app mostra "Oggi", "Storico", "Pianificazione", "Mese", "Anagrafiche" e "Impostazioni"

#### Scenario: Amministratore che non lavora sul campo
- **WHEN** accede un Amministratore con RegistraOre = false
- **THEN** l'app non mostra "Oggi" e apre direttamente "Mese"; la scheda "Pianificazione" resta visibile

#### Scenario: Rotta amministrativa aperta da un Operatore
- **WHEN** un Operatore apre a mano l'URL di una pagina amministrativa, compresa la Pianificazione
- **THEN** l'app lo riporta alla scheda "Oggi"

#### Scenario: Gestore della piattaforma
- **WHEN** accede un utente con GestorePiattaforma
- **THEN** il menu contiene anche la voce "Piattaforma" con l'elenco e la creazione delle aziende

### Requirement: Riservatezza di prezzi e costi
Il sistema MUST NOT restituire a un Operatore tariffe, costi orari, costi di
attrezzature e mezzi, né importi calcolati, nemmeno per i propri interventi.

#### Scenario: Operatore che legge i propri dati
- **WHEN** un Operatore chiama un qualsiasi endpoint non amministrativo
- **THEN** la risposta non contiene campi di prezzo, costo o importo
