## MODIFIED Requirements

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
