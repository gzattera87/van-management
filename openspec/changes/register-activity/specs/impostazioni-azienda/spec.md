## ADDED Requirements

### Requirement: Modalità di chiusura delle voci della lista lavori
L'Amministratore MUST poter scegliere per la propria azienda come gli interventi registrati chiudono le
voci della lista lavori: Totale (basta un'ora registrata) o Parziale (la voce si chiude quando le ore
registrate raggiungono la stima). La modalità predefinita SHALL essere Totale, anche per le aziende già
esistenti.

#### Scenario: Valore predefinito
- **WHEN** l'Amministratore apre le impostazioni di un'azienda appena creata o già esistente prima di questa funzione
- **THEN** trova la modalità di chiusura Totale

#### Scenario: Passaggio a Parziale
- **WHEN** l'Amministratore sceglie la modalità Parziale e salva
- **THEN** le impostazioni mostrano Parziale e la lista lavori applica la nuova regola

#### Scenario: Impostazioni salvate da un client che non conosce il campo
- **WHEN** l'app salva le impostazioni senza indicare la modalità di chiusura
- **THEN** la modalità resta quella salvata

#### Scenario: Valore non ammesso
- **WHEN** l'Amministratore invia una modalità diversa da Totale o Parziale
- **THEN** il sistema risponde 400

#### Scenario: Modalità indipendente per azienda
- **WHEN** l'azienda A passa alla modalità Parziale
- **THEN** l'azienda B resta nella propria modalità

#### Scenario: Operatore che cambia la modalità
- **WHEN** un Operatore chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni`
- **THEN** il sistema risponde 403 e la modalità non cambia

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni`
- **THEN** il sistema risponde 404

#### Scenario: Catalogo dell'Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** la risposta non contiene la modalità di chiusura
