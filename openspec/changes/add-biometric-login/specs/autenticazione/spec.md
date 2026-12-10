# Spec Delta

## MODIFIED Requirements

### Requirement: Sessione persistente sull'app
L'app SHALL mantenere la sessione e l'ultima azienda scelta tra un'apertura e
l'altra finché l'utente non esce esplicitamente. Se sul dispositivo è attivo lo
sblocco biometrico, la sessione resta aperta ma l'app SHALL mostrarsi solo dopo
la conferma biometrica (vedi `sblocco-biometrico`).

#### Scenario: Riapertura dell'app
- **WHEN** l'utente riapre la PWA dopo averla chiusa, senza sblocco biometrico attivo
- **THEN** l'app mostra direttamente la scheda iniziale dell'ultima azienda usata senza richiedere il login

#### Scenario: Riapertura con sblocco biometrico attivo
- **WHEN** l'utente riapre la PWA dopo averla chiusa, con lo sblocco biometrico attivo
- **THEN** l'app mostra la schermata "App bloccata" senza richiedere il login
- **AND** dopo la conferma biometrica mostra la scheda iniziale dell'ultima azienda usata

#### Scenario: Logout
- **WHEN** l'utente sceglie "Esci"
- **THEN** l'app cancella la sessione locale, compresa l'impostazione di sblocco biometrico del dispositivo, e torna alla schermata di login
