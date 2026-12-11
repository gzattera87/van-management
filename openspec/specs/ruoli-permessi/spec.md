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
L'app SHALL mostrare le schede in base al ruolo nell'azienda corrente. L'Amministratore SHALL avere le schede "Oggi"
(solo se registra ore), "Pianificazione", "Gestione" e "Impostazioni"; le altre funzioni amministrative SHALL essere raggiungibili
dalla pagina "Gestione".

#### Scenario: Schede dell'Operatore
- **WHEN** accede un Operatore
- **THEN** l'app mostra solo le schede "Oggi" e "Storico" e il menu con "Esci"

#### Scenario: Schede dell'Amministratore
- **WHEN** accede un Amministratore con RegistraOre = true
- **THEN** l'app mostra, in quest'ordine, solo "Oggi", "Pianificazione", "Gestione" e "Impostazioni"

#### Scenario: Funzioni dell'area Gestione
- **WHEN** un Amministratore apre la scheda "Gestione"
- **THEN** vede le voci "Storico", "Mese", "Dashboard" e "Anagrafiche", e ognuna apre la relativa pagina

#### Scenario: Scheda evidenziata dentro una funzione
- **WHEN** un Amministratore si trova in Storico, Mese, Dashboard, Anagrafiche o in una loro sottopagina, anche arrivandoci da un link diretto
- **THEN** la scheda "Gestione" risulta selezionata

#### Scenario: Ritorno all'elenco
- **WHEN** un Amministratore, dentro una di quelle funzioni, tocca la scheda "Gestione"
- **THEN** l'app torna alla pagina "Gestione"

#### Scenario: Barra su smartphone
- **WHEN** un Amministratore usa l'app su uno schermo largo 360 px o più
- **THEN** tutte le schede sono interamente visibili senza scorrimento orizzontale, con le etichette scritte per intero

#### Scenario: Amministratore che non lavora sul campo
- **WHEN** accede un Amministratore con RegistraOre = false
- **THEN** l'app mostra solo "Pianificazione", "Gestione" e "Impostazioni" e apre direttamente "Mese", con "Gestione" selezionata

#### Scenario: Cambio verso un'azienda in cui è Operatore
- **WHEN** un utente Amministratore in A e Operatore in B passa da A a B
- **THEN** l'app mostra solo "Oggi" e "Storico", senza l'area "Gestione"

#### Scenario: Rotta amministrativa aperta da un Operatore
- **WHEN** un Operatore apre a mano l'URL di una pagina amministrativa, compresa "Gestione" o la Pianificazione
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
