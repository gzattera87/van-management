# backup Specification

## Purpose
Copia notturna del database fuori da Neon e procedura di ripristino verificata.

## Requirements

### Requirement: Copia notturna del database
Il sistema SHALL creare ogni notte una copia completa del database in un archivio esterno e
privato, conservando le copie giornaliere per 30 giorni e una copia al mese per 12 mesi.

#### Scenario: Copia riuscita
- **WHEN** la copia notturna termina
- **THEN** il file è nell'archivio esterno e le Impostazioni mostrano data e ora dell'ultima copia

#### Scenario: Copia fallita
- **WHEN** la copia fallisce o produce un file vuoto
- **THEN** il gestore tecnico riceve un avviso per email

#### Scenario: Copia troppo vecchia
- **WHEN** l'ultima copia riuscita ha più di 48 ore
- **THEN** le Impostazioni mostrano un avviso all'Amministratore

### Requirement: Ripristino verificato
Il ripristino MUST essere documentato e provato almeno una volta prima dell'uso con dati reali.

#### Scenario: Prova di ripristino
- **WHEN** si segue la procedura con l'ultima copia su un database vuoto
- **THEN** l'app si avvia su quel database e mostra gli stessi dati
