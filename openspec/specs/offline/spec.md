# offline Specification

## Purpose

Uso dell'area Officina senza rete, con una coda di invio senza perdite né duplicati.

## Requirements

### Requirement: Consultazione senza rete
L'area Officina SHALL aprirsi senza rete mostrando le commesse attive e le proprie ore delle ultime 4 settimane, con l'ora
dell'ultimo aggiornamento.

#### Scenario: Capannone senza segnale
- **WHEN** Luca apre l'app senza rete
- **THEN** vede i dati salvati e l'indicazione "Offline · dati delle 07:42"

### Requirement: Coda e invio automatico
Senza rete le registrazioni SHALL essere messe in coda sul dispositivo e inviate in ordine al ritorno della connessione.

#### Scenario: Ritorno della rete
- **WHEN** il telefono torna online con 3 registrazioni in coda
- **THEN** l'app le invia e mostra "3 registrazioni inviate"

#### Scenario: Registrazione rifiutata
- **WHEN** una registrazione in coda riguarda un mese passato in verifica
- **THEN** resta "Da correggere" con il messaggio del server e le altre partono comunque

### Requirement: Coda separata e protetta
La coda SHALL essere separata per azienda e utente. L'app MUST chiedere conferma prima dell'uscita se la coda non è vuota.

#### Scenario: Cambio azienda
- **WHEN** l'utente cambia azienda con elementi in coda
- **THEN** ciascuno è inviato all'azienda in cui è stato creato

#### Scenario: Uscita con coda non vuota
- **WHEN** Luca esce con 2 registrazioni non inviate
- **THEN** l'app avvisa che andranno perse e chiede conferma
