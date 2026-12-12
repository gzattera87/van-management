# Spec Delta

## ADDED Requirements

### Requirement: Assenze pianificate nel futuro
Un'assenza MUST poter avere qualunque data futura, senza limite di orizzonte, con le stesse regole di
un'assenza passata (tipo, giornata intera o minuti, sovrapposizioni, stato del mese). Le assenze future MUST
essere modificabili ed eliminabili come le altre e SHALL ridurre la capienza del dipendente nell'occupazione
della pianificazione e nella simulazione della settimana dal momento in cui sono registrate.

#### Scenario: Ferie del mese prossimo
- **WHEN** l'11/12 Luca registra per sé "Ferie" dal 05/01 al 09/01
- **THEN** il sistema risponde 201 e crea un'assenza a giornata intera per ogni giorno lavorativo dell'intervallo

#### Scenario: Data molto lontana
- **WHEN** Luca registra un "Permesso" di 2 h per una data fra 14 mesi
- **THEN** il sistema risponde 201

#### Scenario: Effetto sulla capienza
- **WHEN** Marco lavora 8 h al giorno e registra oggi un permesso di 3 h per giovedì prossimo
- **THEN** l'occupazione della pianificazione mostra per Marco giovedì prossimo una capienza di 5 h
- **AND** la simulazione di quella settimana considera per Marco giovedì solo 5 h disponibili

#### Scenario: Ferie future e lavoro già pianificato
- **WHEN** Marco ha un lavoro pianificato mercoledì prossimo e registra Ferie a giornata intera per quel giorno
- **THEN** la pianificazione segnala il lavoro di Marco con "Assente" e la sua occupazione oltre la capienza

#### Scenario: Assenza futura eliminata
- **WHEN** Luca elimina le ferie registrate per lunedì prossimo
- **THEN** la sua capienza di lunedì prossimo nella pianificazione torna alle ore di lavoro al giorno

#### Scenario: Assenza futura di un collega
- **WHEN** un Operatore legge, modifica o elimina l'assenza futura di un collega
- **THEN** il sistema risponde 404

#### Scenario: Assenza futura in un'altra azienda
- **WHEN** l'Amministratore dell'azienda A registra un'assenza futura indicando un dipendente dell'azienda B
- **THEN** il sistema risponde 400
- **AND** un utente che non è dipendente dell'azienda A che chiama le assenze dell'azienda A riceve 404
