# stipendi Specification

## Purpose

Compensi mensili comunicati dal consulente, stato dei pagamenti e costo orario effettivo, visibili solo all'Amministratore.

## Requirements

### Requirement: Compensi del mese
L'Amministratore MUST poter registrare per ogni dipendente e mese netto, lordo, costo azienda e data di pagamento, anche per le mensilità aggiuntive. I collaboratori MUST essere esclusi.

#### Scenario: Tabella del mese
- **WHEN** l'Amministratore apre marzo 2027
- **THEN** vede una riga per ogni dipendente attivo nel mese, anche senza importi

#### Scenario: Costo non ancora comunicato
- **WHEN** salva il netto senza il costo azienda
- **THEN** il compenso è salvato e segnalato come incompleto

#### Scenario: Importi incoerenti
- **WHEN** il netto supera il lordo
- **THEN** il sistema risponde 400

#### Scenario: Pagamento di più persone
- **WHEN** segna come pagati tre compensi con la stessa data
- **THEN** risultano tutti pagati in quella data

#### Scenario: Dipendente di un'altra azienda
- **WHEN** si registra un compenso per un dipendente di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Collaboratori esclusi
- **WHEN** l'Amministratore apre un mese in cui Paolo, collaboratore, ha registrato ore
- **THEN** la tabella non contiene Paolo

#### Scenario: Compenso per un collaboratore
- **WHEN** si registra un compenso mensile per un collaboratore
- **THEN** il sistema risponde 400

#### Scenario: Costo orario effettivo di un collaboratore
- **WHEN** si chiede il costo orario effettivo di un collaboratore
- **THEN** il sistema risponde 409, perché la sua tariffa è concordata

### Requirement: Riservatezza dei compensi
I compensi MUST essere accessibili solo all'Amministratore, e nessun'altra vista SHALL rivelarne l'esistenza o il totale.

#### Scenario: Ufficio o Operatore
- **WHEN** un utente Ufficio o un Operatore chiama una rotta degli stipendi
- **THEN** il sistema risponde 403

#### Scenario: Previsione di cassa dell'Ufficio
- **WHEN** l'Ufficio apre la previsione di cassa
- **THEN** non trova stipendi né indicazioni che manchino

### Requirement: Costo orario effettivo
Il sistema SHALL calcolare il costo orario effettivo dai costi aziendali e dalle ore registrate e confrontarlo con quello in uso.

#### Scenario: Confronto
- **GIVEN** 34.800,00 € di costo e 1.740 ore negli ultimi 12 mesi chiusi
- **WHEN** l'Amministratore apre il confronto
- **THEN** il costo effettivo è 20,00 €/h

#### Scenario: Nuova decorrenza
- **WHEN** sceglie "Usa questo costo" dal 1 aprile
- **THEN** nasce una decorrenza da quella data e i mesi chiusi non cambiano

#### Scenario: Pochi mesi
- **WHEN** ci sono meno di 3 mesi completi
- **THEN** il sistema indica che i dati non bastano, senza proporre un valore
