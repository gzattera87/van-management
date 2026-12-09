# fatturazione Specification

## Purpose
Stato di fatturazione per cliente e mese dopo la chiusura, con numero e data fattura e segnalazione del totale cambiato dopo la fattura.

## Requirements

### Requirement: Stato di fatturazione per cliente e mese
Per ogni cliente di un mese chiuso l'Amministratore MUST poter impostare lo stato
DaFatturare, Fatturato (con numero e data fattura obbligatori) o NonDaFatturare
(es. omaggio, garanzia), con una nota facoltativa.

#### Scenario: Registrazione della fattura
- **WHEN** l'Amministratore segna Giulia Verdi novembre come Fatturato con numero "45/2026" e data 05/12/2026
- **THEN** il riepilogo mostra il cliente come fatturato con numero e data

#### Scenario: Fatturato senza numero
- **WHEN** l'Amministratore imposta Fatturato senza numero o data
- **THEN** il sistema risponde 400

#### Scenario: Mese non chiuso
- **WHEN** l'Amministratore imposta lo stato di fatturazione su un mese non chiuso
- **THEN** il sistema risponde 409 con "Chiudi prima il mese"

#### Scenario: Da fatturare in evidenza
- **WHEN** l'Amministratore apre la scheda Mese
- **THEN** vede il numero di clienti ancora DaFatturare per ogni mese chiuso

### Requirement: Totale cambiato dopo la fattura
Se un mese viene riaperto e richiuso, il sistema SHALL conservare lo stato di
fatturazione di ogni cliente e, se il totale di un cliente Fatturato è cambiato,
SHALL segnalarlo con il totale fatturato e il nuovo totale.

#### Scenario: Correzione dopo la fattura
- **WHEN** dopo la fattura di Giulia Verdi (1.506,16) il mese viene riaperto, si aggiunge un intervento e lo si richiude
- **THEN** Giulia Verdi resta Fatturato e mostra l'avviso "Totale cambiato: fatturati 1.506,16, ora 1.590,34"

#### Scenario: Avviso alla riapertura
- **WHEN** l'Amministratore riapre un mese con clienti Fatturato
- **THEN** l'app avvisa "Ci sono già fatture emesse per questo mese" prima di confermare
