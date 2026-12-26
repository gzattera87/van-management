# Spec Delta

## MODIFIED Requirements

### Requirement: Dati per la fattura elettronica
L'Amministratore MUST poter impostare regime fiscale, dati REA, capitale sociale, prefisso del numero e ultimo numero
usato nell'anno. I termini di pagamento predefiniti SHALL essere quelli della condizione di pagamento predefinita.

#### Scenario: Ultimo numero usato
- **WHEN** l'Amministratore indica 14 come ultimo numero del 2027 prima di emettere fatture
- **THEN** la prima emissione del 2027 riceve il numero 15

#### Scenario: Prefisso troppo lungo
- **WHEN** il prefisso ha più di 6 caratteri
- **THEN** il sistema risponde 400

#### Scenario: Termini di pagamento
- **WHEN** l'Amministratore cerca i termini predefiniti nelle Impostazioni
- **THEN** trova un collegamento alle condizioni di pagamento

#### Scenario: Ufficio
- **WHEN** un utente Ufficio modifica questi dati
- **THEN** il sistema risponde 403
