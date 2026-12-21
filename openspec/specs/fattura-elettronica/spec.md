# fattura-elettronica Specification

## Purpose

Generazione e controllo dell'XML FatturaPA e tracciamento manuale del suo stato sul portale dell'Agenzia delle Entrate.

## Requirements

### Requirement: XML conforme
All'emissione il sistema SHALL generare un XML FatturaPA valido sullo schema ufficiale in vigore e MUST rifiutare
l'emissione se i controlli falliscono, indicando cosa correggere.

#### Scenario: Cliente privato
- **WHEN** si emette una fattura a Marco Riva, con codice fiscale e senza codice SDI
- **THEN** l'XML riporta nome e cognome separati e codice destinatario `0000000`

#### Scenario: Dati del cliente incompleti
- **WHEN** al cliente mancano CAP e codice fiscale
- **THEN** il sistema risponde 400 elencando i due dati mancanti

#### Scenario: Dati dell'azienda incompleti
- **WHEN** all'azienda mancano partita IVA o sede
- **THEN** il sistema risponde 400 e rimanda alle Impostazioni

#### Scenario: Pubblica Amministrazione
- **WHEN** il cliente è un ente con codice ufficio di 6 caratteri
- **THEN** il sistema risponde 400 con "Fatture alla PA non gestite"

#### Scenario: Caratteri particolari
- **WHEN** una descrizione contiene emoji o caratteri di controllo
- **THEN** l'XML li omette e resta valido

### Requirement: Nome del file
Ogni XML SHALL avere un nome unico per azienda, anche dopo uno scarto, nel formato previsto dallo SdI.

#### Scenario: Reinvio dopo lo scarto
- **WHEN** si corregge e si emette di nuovo una fattura scartata
- **THEN** il numero resta lo stesso e il nome del file è nuovo

### Requirement: Stato sul portale
Amministratore e Ufficio MUST poter segnare una fattura come caricata o scartata. Il sistema SHALL segnalare le
fatture emesse e non ancora caricate.

#### Scenario: Fattura dimenticata
- **WHEN** una fattura è emessa da 8 giorni e non risulta caricata
- **THEN** la pagina iniziale la mostra in evidenza

#### Scenario: Scarto
- **WHEN** si segna una fattura come scartata indicando il motivo
- **THEN** la fattura si può correggere mantenendo numero e data

#### Scenario: Fattura caricata
- **WHEN** si prova a correggere una fattura caricata
- **THEN** il sistema risponde 409 e propone la nota di credito

### Requirement: PDF di cortesia
Il PDF della fattura SHALL indicare che è una copia priva di valore fiscale.

#### Scenario: Scarico del PDF
- **WHEN** si scarica il PDF di una fattura emessa
- **THEN** il documento riporta la dicitura e gli stessi totali dell'XML
