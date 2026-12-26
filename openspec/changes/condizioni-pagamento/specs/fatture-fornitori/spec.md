# Spec Delta

## ADDED Requirements

### Requirement: Scadenze dalla condizione del fornitore
Se per una fattura ricevuta le scadenze non sono indicate, né a mano né nel file, il sistema SHALL calcolarle dalla condizione di acquisto del fornitore. Senza condizione SHALL nascere una sola scadenza alla data della fattura. Le note di credito MUST NOT avere rate.

#### Scenario: File senza dati di pagamento
- **GIVEN** un fornitore con condizione "30/60 fine mese"
- **WHEN** si importa una sua fattura senza dati di pagamento
- **THEN** l'anteprima mostra due scadenze calcolate e indica che vengono dalla condizione

#### Scenario: File con le scadenze
- **WHEN** il file contiene le scadenze
- **THEN** valgono quelle del file, qualunque sia la condizione del fornitore

#### Scenario: Inserimento a mano
- **WHEN** si registra una fattura senza indicare le scadenze
- **THEN** nascono quelle della condizione del fornitore

#### Scenario: Fornitore senza condizione
- **WHEN** il fornitore non ha una condizione
- **THEN** nasce una sola scadenza alla data della fattura

#### Scenario: Fattura di un'altra azienda
- **WHEN** si apre la fattura ricevuta di un'altra azienda
- **THEN** il sistema risponde 404
