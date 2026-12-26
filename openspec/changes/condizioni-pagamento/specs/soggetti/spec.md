# Spec Delta

## ADDED Requirements

### Requirement: Pagamento abituale del soggetto
Amministratore e Ufficio MUST poter indicare su un soggetto condizione e modalità di pagamento, facoltative: una coppia per le vendite, se è cliente o potenziale, e una per gli acquisti, se è fornitore.

#### Scenario: Cliente con accordo proprio
- **WHEN** l'Ufficio assegna a "Camper Sud srl" "30/60 fine mese" e "Ri.Ba."
- **THEN** i suoi nuovi preventivi e le sue nuove fatture libere le propongono

#### Scenario: Cliente e fornitore
- **WHEN** "Elettronica Nord srl" paga a 30 giorni ed è pagata a 60
- **THEN** le due condizioni restano distinte

#### Scenario: Cambio dell'accordo
- **WHEN** si cambia la condizione di un cliente
- **THEN** i suoi documenti esistenti non cambiano

#### Scenario: Condizione disattivata
- **WHEN** la condizione del cliente è disattivata
- **THEN** i nuovi documenti propongono la predefinita dell'azienda

#### Scenario: Riferimento di un'altra azienda
- **WHEN** si salva un soggetto con una condizione o una modalità di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva un soggetto
- **THEN** il sistema risponde 403
