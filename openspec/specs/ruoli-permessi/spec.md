# ruoli-permessi Specification

## Purpose
Ruoli Amministratore, Ufficio e Operatore per azienda, aree dell'app per ruolo e riservatezza di prezzi, costi e importi.

## Requirements

### Requirement: Ruoli nell'azienda
Ogni Dipendente MUST avere esattamente un ruolo nella propria azienda: Amministratore, Ufficio
oppure Operatore. Le rotte `/admin` SHALL essere riservate all'Amministratore, le rotte
`/gestione` all'Amministratore e all'Ufficio.

#### Scenario: Ufficio su una rotta di gestione
- **WHEN** un utente Ufficio chiama un endpoint sotto `/api/v1/aziende/{aziendaId}/gestione/`
- **THEN** il sistema esegue la richiesta

#### Scenario: Ufficio su una rotta amministrativa
- **WHEN** un utente Ufficio chiama un endpoint sotto `/api/v1/aziende/{aziendaId}/admin/`
- **THEN** il sistema risponde 403

#### Scenario: Operatore su una rotta di gestione
- **WHEN** un Operatore chiama un endpoint sotto `/gestione/` o `/admin/`
- **THEN** il sistema risponde 403

#### Scenario: Utente di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A chiama una rotta dell'azienda B, di cui non è dipendente
- **THEN** il sistema risponde 404

#### Scenario: Ruoli diversi in due aziende
- **WHEN** un utente è Amministratore in A e Operatore in B
- **THEN** le rotte `/gestione` di A rispondono e quelle di B danno 403

### Requirement: Aree dell'app in base al ruolo
L'app SHALL aprire l'area Gestione per Amministratore e Ufficio e l'area Officina per
l'Operatore. Il menu SHALL mostrare solo le voci permesse dal ruolo nell'azienda corrente.

#### Scenario: Accesso dell'Ufficio
- **WHEN** accede un utente Ufficio
- **THEN** l'app apre l'area Gestione senza le voci "Dipendenti" e "Impostazioni"

#### Scenario: Accesso dell'Operatore
- **WHEN** accede un Operatore
- **THEN** l'app apre l'area Officina e il menu laterale di Gestione non è presente

#### Scenario: Pagina non permessa aperta da un link
- **WHEN** un Operatore apre a mano l'indirizzo di una pagina di Gestione
- **THEN** l'app lo riporta all'area Officina

#### Scenario: Amministratore che lavora in officina
- **WHEN** accede un Amministratore con RegistraOre = true
- **THEN** il menu gli permette di passare all'area Officina e di tornare

### Requirement: Riservatezza di prezzi e costi
Il sistema MUST NOT restituire a un Operatore prezzi, costi, margini o importi. Il costo orario
dei singoli dipendenti SHALL essere restituito solo all'Amministratore.

#### Scenario: Operatore che legge i dati
- **WHEN** un Operatore chiama un qualsiasi endpoint a lui permesso
- **THEN** la risposta non contiene campi di prezzo, costo, margine o importo

#### Scenario: Ufficio e costo dei dipendenti
- **WHEN** un utente Ufficio riceve l'elenco dei nomi dei dipendenti
- **THEN** la risposta non contiene il costo orario
