## MODIFIED Requirements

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
