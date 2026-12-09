## ADDED Requirements

### Requirement: Creazione idempotente
La creazione di un intervento MAY includere `chiaveClient` (UUID); se esiste già un
intervento dello stesso dipendente con quella chiave, il sistema SHALL restituire
quell'intervento con 200 senza crearne un altro.

#### Scenario: Invio ripetuto
- **WHEN** il client invia due volte lo stesso intervento con la stessa `chiaveClient`
- **THEN** la prima risposta è 201, la seconda 200 con lo stesso `id`

#### Scenario: Chiave di un altro dipendente
- **WHEN** un Operatore invia una `chiaveClient` già usata da un collega
- **THEN** il sistema risponde 409 senza rivelare l'intervento del collega
