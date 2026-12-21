## ADDED Requirements

### Requirement: Dati per la fattura elettronica
L'Amministratore MUST poter impostare regime fiscale, dati REA, capitale sociale, prefisso del numero, giorni di
pagamento predefiniti e ultimo numero usato nell'anno.

#### Scenario: Ultimo numero usato
- **WHEN** l'Amministratore indica 14 come ultimo numero del 2027 prima di emettere fatture
- **THEN** la prima emissione del 2027 riceve il numero 15

#### Scenario: Prefisso troppo lungo
- **WHEN** il prefisso ha più di 6 caratteri
- **THEN** il sistema risponde 400

#### Scenario: Ufficio
- **WHEN** un utente Ufficio modifica questi dati
- **THEN** il sistema risponde 403
