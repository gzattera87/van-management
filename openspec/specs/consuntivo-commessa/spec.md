# consuntivo-commessa Specification

## Purpose

Confronto tra costi previsti ed effettivi di una commessa, margine, costi esterni, proposta di fattura e chiusura.

## Requirements

### Requirement: Costi esterni
Amministratore e Ufficio MUST poter registrare sulla commessa lavorazioni di terzi, acquisti diretti e altri costi, al netto dell'IVA.
Una lavorazione di terzi SHALL poter essere il compenso a corpo di un collaboratore: il fornitore è quello a cui è collegato.

#### Scenario: Verniciatura esterna
- **WHEN** l'Ufficio registra 450,00 € per la verniciatura di un fornitore
- **THEN** il consuntivo li comprende tra gli altri costi

#### Scenario: Fornitore di un'altra azienda
- **WHEN** si indica un fornitore di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Compenso a corpo
- **WHEN** l'Ufficio registra 600,00 € come compenso a corpo di Paolo, collaboratore
- **THEN** il costo riporta Paolo e il fornitore a cui è collegato

#### Scenario: Persona non valida
- **WHEN** si registra un compenso a corpo per un dipendente assunto o per una persona di un'altra azienda
- **THEN** il sistema risponde 400 sul campo `collaboratoreId`

#### Scenario: Tipo di costo non adatto
- **WHEN** si indica un collaboratore su un acquisto diretto o su un altro costo
- **THEN** il sistema risponde 400 sul campo `collaboratoreId`

#### Scenario: Operatore
- **WHEN** un Operatore, anche collaboratore, chiede i costi esterni di una commessa
- **THEN** il sistema risponde 403 e non riceve importi

### Requirement: Confronto tra previsto ed effettivo
Il sistema SHALL confrontare per manodopera, materiali e altri costi il budget con i valori effettivi e calcolare il margine di commessa.

#### Scenario: Commessa con scostamento
- **GIVEN** ricavo 1.061,50 € e costo previsto 701,20 €
- **WHEN** risultano 195 minuti a 25,50 €/h e materiali per 634,40 €
- **THEN** il costo effettivo è 717,28 € e il margine 344,22 €, contro 360,30 € previsti

#### Scenario: Minuteria non gestita a magazzino
- **WHEN** il budget contiene viti non gestite a magazzino per 8,00 €
- **THEN** il costo effettivo le conta per 8,00 €

#### Scenario: Dati mancanti
- **WHEN** ci sono ore senza costo orario o materiali senza costo
- **THEN** il margine è indicato come parziale, con l'elenco di ciò che manca

#### Scenario: Commessa di un'altra azienda
- **WHEN** si chiede il consuntivo di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

### Requirement: Riservatezza del costo reale
Il costo reale della manodopera SHALL essere visibile solo all'Amministratore. L'Ufficio SHALL vedere la manodopera a costi standard,
indicata come stima.

#### Scenario: Ufficio
- **WHEN** l'Ufficio apre il consuntivo
- **THEN** la manodopera usa il costo standard della lavorazione e la risposta non contiene il costo reale

#### Scenario: Ufficio sulla rotta amministrativa
- **WHEN** un utente Ufficio chiama `/admin/commesse/{id}/consuntivo`
- **THEN** il sistema risponde 403

#### Scenario: Operatore
- **WHEN** un Operatore chiede un consuntivo
- **THEN** il sistema risponde 403

### Requirement: Fattura a consuntivo
Per un Intervento senza preventivo il sistema SHALL proporre una bozza di fattura con materiali prelevati al prezzo del listino della commessa (o al prezzo base), ore alla tariffa della lavorazione e costi esterni con il ricarico indicato.
Le ore comprese in un compenso a corpo MUST NOT generare righe: al loro posto c'è il costo esterno.

#### Scenario: Piccola manutenzione
- **GIVEN** un Intervento con una pompa a prezzo base 95,00 € e 90 minuti a 42,00 €/h
- **WHEN** l'Ufficio chiede la fattura a consuntivo
- **THEN** la bozza ha righe da 95,00 € e 63,00 €, modificabili prima dell'emissione

#### Scenario: Con listino
- **GIVEN** lo stesso Intervento con un listino che prezza la pompa 88,00 €
- **WHEN** l'Ufficio chiede la fattura a consuntivo
- **THEN** la riga della pompa è di 88,00 € e la bozza riporta il listino

#### Scenario: Ricavo ancora da fatturare
- **WHEN** si apre il consuntivo di quell'Intervento prima di fatturarlo
- **THEN** il ricavo stimato usa gli stessi prezzi della proposta

#### Scenario: Commessa con preventivo
- **WHEN** si chiede la fattura a consuntivo di una commessa con preventivo
- **THEN** il sistema risponde 409 e propone il saldo

#### Scenario: Commessa di un'altra azienda
- **WHEN** si chiede la fattura a consuntivo di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiede la fattura a consuntivo
- **THEN** il sistema risponde 403 e non riceve importi

#### Scenario: Ore a corpo
- **GIVEN** un Intervento con 600 minuti di Paolo e un suo compenso a corpo di 600,00 €
- **WHEN** l'Ufficio chiede la fattura a consuntivo con ricarico del 10%
- **THEN** la bozza ha una riga da 660,00 € e nessuna riga per quelle ore

### Requirement: Chiusura del consuntivo
L'Amministratore MUST poter chiudere il consuntivo di una commessa consegnata, congelandone i valori. Dopo la chiusura ore, prelievi e costi
MUST essere rifiutati.

#### Scenario: Importi da fatturare
- **WHEN** si chiude una commessa non del tutto fatturata senza conferma
- **THEN** il sistema risponde 409 indicando il residuo

#### Scenario: Ore dopo la chiusura
- **WHEN** si registrano ore su una commessa con consuntivo chiuso
- **THEN** il sistema risponde 409

#### Scenario: Riapertura
- **WHEN** l'Amministratore riapre il consuntivo con un motivo
- **THEN** i valori tornano calcolati e il motivo resta registrato
