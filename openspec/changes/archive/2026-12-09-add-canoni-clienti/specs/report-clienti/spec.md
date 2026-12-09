## ADDED Requirements

### Requirement: Report dei clienti a canone
Il report di un cliente a canone SHALL mostrare la voce "Canone mensile" con il
periodo, l'elenco degli interventi compresi con le sole durate (senza importi) e,
separatamente, le voci extra canone con i rispettivi importi.

#### Scenario: PDF per il condominio
- **WHEN** l'Amministratore genera il PDF dettagliato del condominio a canone
- **THEN** il PDF mostra il canone, gli interventi compresi con data, persone, attività e ore, e la sezione "Extra canone" con importi e totale
