# periodi Specification

## Purpose

Stati del mese, anomalie e chiusura, con il costo orario congelato sulle ore registrate.

## Requirements

### Requirement: Stati del mese
Ogni mese SHALL essere Aperto, InVerifica o Chiuso. Solo l'Amministratore MUST poter cambiare stato; riaprire un mese chiuso
richiede un motivo.

#### Scenario: Chiusura diretta
- **WHEN** si chiude un mese Aperto
- **THEN** il sistema risponde 409 con "Avvia prima la verifica"

#### Scenario: Riapertura senza motivo
- **WHEN** si riapre un mese chiuso senza motivo
- **THEN** il sistema risponde 400

#### Scenario: Ufficio o Operatore
- **WHEN** un utente Ufficio o un Operatore cambia lo stato di un mese
- **THEN** il sistema risponde 403

#### Scenario: Aziende indipendenti
- **WHEN** l'azienda A chiude un mese
- **THEN** lo stesso mese dell'azienda B non cambia

### Requirement: Modifiche in base allo stato
Ore e assenze SHALL essere modificabili da tutti in un mese Aperto, solo dall'Amministratore in InVerifica, da nessuno in un
mese Chiuso.

#### Scenario: Operatore in verifica
- **WHEN** un Operatore modifica le ore di un mese InVerifica
- **THEN** il sistema risponde 409 con "Il mese è in verifica: chiedi all'amministratore"

#### Scenario: Spostamento verso un mese chiuso
- **WHEN** si sposta una registrazione in un mese chiuso
- **THEN** il sistema risponde 409

### Requirement: Anomalie e chiusura
La verifica SHALL elencare giorni senza ore, giornate lunghe, ore in giorni di assenza, attività interne elevate e costi orari
mancanti. I costi mancanti MUST bloccare la chiusura; le altre richiedono conferma.
Per un collaboratore il giorno senza ore SHALL essere segnalato solo se aveva un lavoro pianificato e il costo
MUST NOT essere richiesto per le ore comprese in un compenso a corpo.

#### Scenario: Costo orario mancante
- **WHEN** Marco ha ore a marzo e nessun costo orario in vigore
- **THEN** la chiusura di marzo è rifiutata con il nome di Marco

#### Scenario: Giorno coperto da ferie
- **WHEN** Marco ha ferie a giornata intera e nessuna ora
- **THEN** il giorno non è un'anomalia

#### Scenario: Collaboratore non previsto
- **WHEN** Paolo, collaboratore, non ha ore né lavori pianificati per martedì
- **THEN** martedì non è un'anomalia

#### Scenario: Collaboratore atteso
- **WHEN** Paolo aveva un lavoro pianificato per martedì e non ha registrato ore né indisponibilità
- **THEN** martedì è segnalato come giorno senza ore

#### Scenario: Collaboratore solo a corpo
- **WHEN** Paolo non ha una tariffa e tutte le sue ore del mese sono su commesse con un suo compenso a corpo
- **THEN** il mese si può chiudere

### Requirement: Costo orario congelato
La chiusura SHALL salvare su ogni registrazione il costo orario in vigore in quel giorno; un cambio successivo MUST NOT
modificarlo.

#### Scenario: Aumento inserito in ritardo
- **GIVEN** marzo chiuso con Luca a 24,00 €/h
- **WHEN** ad aprile si registra un costo di 25,50 €/h con decorrenza 1 marzo
- **THEN** le ore di marzo restano a 24,00 €/h, salvo riaprire e richiudere il mese
