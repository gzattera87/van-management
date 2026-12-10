# Spec Delta

## ADDED Requirements

### Requirement: Notifiche dei lavori pianificati
Il sistema SHALL notificare al dipendente, su tutti i suoi dispositivi registrati,
l'assegnazione di un lavoro, lo spostamento di data, ora o indirizzo e
l'annullamento o la rimozione dal lavoro, solo per lavori di oggi o futuri. La
notifica SHALL contenere il nome dell'azienda se l'utente è in più aziende e
SHALL aprire l'agenda alla data del lavoro.

#### Scenario: Lavoro assegnato
- **WHEN** l'Amministratore assegna a Luca il lavoro di giovedì alle 8:00 da Giulia Verdi
- **THEN** Luca riceve "Nuovo lavoro: Giulia Verdi · gio 12/12 8:00"

#### Scenario: Lavoro spostato
- **WHEN** l'Amministratore sposta il lavoro a venerdì
- **THEN** Luca e Marco ricevono "Lavoro spostato: Giulia Verdi · ven 13/12 8:00"

#### Scenario: Lavoro annullato o dipendente tolto
- **WHEN** l'Amministratore annulla il lavoro o toglie Marco
- **THEN** il dipendente interessato riceve "Lavoro annullato: Giulia Verdi · gio 12/12"

#### Scenario: Modifica delle sole note
- **WHEN** l'Amministratore cambia solo le note o le attività previste
- **THEN** il sistema non invia notifiche

#### Scenario: Lavoro nel passato
- **WHEN** l'Amministratore registra a posteriori un lavoro di ieri
- **THEN** il sistema non invia notifiche

#### Scenario: Invio non riuscito
- **WHEN** FCM non è raggiungibile durante il salvataggio di un lavoro
- **THEN** il lavoro viene salvato comunque e l'errore viene solo registrato nel log
