# Spec Delta

## MODIFIED Requirements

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
