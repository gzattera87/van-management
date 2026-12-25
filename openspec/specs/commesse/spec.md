# commesse Specification

## Purpose

Commesse di allestimento e di intervento: apertura, stati, budget congelato, fasi, varianti, acconti e conferma d'ordine.

## Requirements

### Requirement: Apertura di una commessa di allestimento
Amministratore e Ufficio MUST poter aprire una commessa da un preventivo accettato. Il sistema
SHALL assegnare il numero, copiare cliente, veicolo e titolo e creare budget e fasi.

#### Scenario: Da preventivo accettato
- **GIVEN** un preventivo accettato con un assieme che ha una batteria, 10 m di cavo con scarto 10% e 180 minuti di impianto elettrico
- **WHEN** l'Ufficio apre la commessa
- **THEN** il budget ha una batteria, 11 m di cavo e 180 minuti, e c'è una fase "Impianto elettrico" da 180 minuti

#### Scenario: Preventivo non accettato
- **WHEN** si apre una commessa da un preventivo inviato o rifiutato
- **THEN** il sistema risponde 409

#### Scenario: Preventivo già usato
- **WHEN** si apre una seconda commessa dallo stesso preventivo
- **THEN** il sistema risponde 409 indicando la commessa esistente, salvo che sia annullata

#### Scenario: Allestimento senza preventivo
- **WHEN** si apre una commessa di Allestimento senza preventivo
- **THEN** il sistema risponde 400

#### Scenario: Preventivo di un'altra azienda
- **WHEN** si indica un preventivo, un cliente o un veicolo di un'altra azienda
- **THEN** il sistema risponde 400

### Requirement: Commessa di intervento
Amministratore e Ufficio MUST poter aprire una commessa di Intervento indicando solo cliente, veicolo
e titolo, oppure partendo da un preventivo rapido accettato.

#### Scenario: Manutenzione senza preventivo
- **WHEN** l'Ufficio apre un Intervento "Sostituzione pompa acqua" per il veicolo di Marco Riva
- **THEN** la commessa è DaIniziare, senza budget, con una fase "Manutenzione" senza minuti previsti

#### Scenario: Da preventivo rapido
- **WHEN** si apre una commessa da un preventivo rapido accettato
- **THEN** il tipo proposto è Intervento e il budget viene dal preventivo

### Requirement: Budget congelato
Il budget SHALL conservare quantità, minuti e costi del momento dell'apertura e MUST cambiare solo con
varianti accettate.

#### Scenario: Costo di un articolo cambiato dopo
- **WHEN** dopo l'apertura aumenta il costo di un articolo
- **THEN** il budget della commessa non cambia

#### Scenario: Modifica delle fasi
- **WHEN** l'Ufficio porta una fase da 180 a 240 minuti
- **THEN** la fase cambia e il budget resta di 180 minuti

#### Scenario: Costo mancante
- **WHEN** un materiale non ha costo
- **THEN** il budget è indicato come parziale, con l'elenco delle voci senza costo

### Requirement: Stati della commessa
Una commessa SHALL passare da DaIniziare a InLavorazione, Completata e Consegnata; MAY essere Sospesa
e ripresa, oppure Annullata con un motivo finché non è consegnata.

#### Scenario: Inizio senza veicolo
- **WHEN** si porta in lavorazione una commessa senza veicolo
- **THEN** il sistema risponde 400 sul campo `veicoloId`

#### Scenario: Completamento con fasi aperte
- **WHEN** si completa una commessa con due fasi non fatte senza conferma
- **THEN** il sistema risponde 409 con l'elenco delle fasi

#### Scenario: Annullamento senza motivo
- **WHEN** si annulla una commessa senza motivo
- **THEN** il sistema risponde 400

#### Scenario: Transizione non ammessa
- **WHEN** si consegna una commessa DaIniziare
- **THEN** il sistema risponde 409

#### Scenario: Riapertura dopo la consegna
- **WHEN** l'Ufficio riapre una commessa Consegnata
- **THEN** il sistema risponde 403, mentre l'Amministratore può farlo

### Requirement: Varianti in corso d'opera
Le aggiunte o le rinunce dopo l'apertura SHALL essere gestite come preventivi di variante. Solo una
variante accettata MUST modificare budget, ricavo previsto e fasi.

#### Scenario: Aggiunta accettata
- **GIVEN** una commessa con ricavo previsto 1.140,00 €
- **WHEN** il cliente accetta una variante da 300,00 € con 120 minuti di montaggio
- **THEN** il ricavo previsto è 1.440,00 € e le fasi comprendono i 120 minuti in più

#### Scenario: Voce tolta
- **WHEN** si accetta una variante con una riga di quantità negativa
- **THEN** budget e ricavo previsto diminuiscono

#### Scenario: Variante non accettata
- **WHEN** una variante è in bozza, inviata o rifiutata
- **THEN** budget, ricavo e fasi non cambiano

#### Scenario: Commessa consegnata
- **WHEN** si accetta una variante di una commessa consegnata
- **THEN** il sistema risponde 409

### Requirement: Acconti e conferma d'ordine
Amministratore e Ufficio MUST poter definire gli acconti in percentuale o in importo; il saldo SHALL
essere calcolato come differenza. Il sistema SHALL generare e conservare la conferma d'ordine in PDF.

#### Scenario: Acconto del 30%
- **WHEN** su un ricavo previsto di 1.140,00 € si definisce un acconto del 30%
- **THEN** l'acconto è 342,00 € e il saldo 798,00 €, IVA esclusa

#### Scenario: Acconti oltre il totale
- **WHEN** gli acconti superano il ricavo previsto
- **THEN** il sistema risponde 400

#### Scenario: Contenuto della conferma
- **WHEN** si genera la conferma d'ordine
- **THEN** riporta lavori, totali, acconti e date previste, senza costi né margine

### Requirement: Accesso alle commesse
Le rotte di gestione delle commesse SHALL essere riservate ad Amministratore e Ufficio.

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/commesse`
- **THEN** il sistema risponde 403

#### Scenario: Commessa di un'altra azienda
- **WHEN** si apre la commessa di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Modifica contemporanea
- **WHEN** si salva una commessa che un'altra persona ha modificato nel frattempo
- **THEN** il sistema risponde 409

### Requirement: Vincoli di pianificazione delle fasi
Amministratore e Ufficio MUST poter indicare su una fase inizio minimo, scadenza, persona preferita e la fase dopo cui viene.

#### Scenario: Precedenza circolare
- **WHEN** si imposta A dopo B e B dopo A
- **THEN** il sistema risponde 400

#### Scenario: Fase di un'altra commessa
- **WHEN** si indica come precedente una fase di un'altra commessa
- **THEN** il sistema risponde 400

#### Scenario: Date invertite
- **WHEN** la scadenza precede l'inizio minimo
- **THEN** il sistema risponde 400

### Requirement: Listino della commessa
Una commessa aperta da un preventivo SHALL ereditarne il listino, non modificabile. Un Intervento senza preventivo SHALL ricevere quello del cliente, modificabile da Amministratore e Ufficio finché non è fatturato.

#### Scenario: Da preventivo accettato
- **WHEN** si apre la commessa da un preventivo con "Rivenditori", anche se il cliente nel frattempo ha un altro predefinito
- **THEN** la commessa ha "Rivenditori"

#### Scenario: Intervento senza preventivo
- **WHEN** l'Ufficio apre un Intervento per un cliente con "Rivenditori"
- **THEN** il listino proposto è "Rivenditori" e si può cambiare

#### Scenario: Commessa con preventivo
- **WHEN** si cambia il listino di una commessa nata da un preventivo
- **THEN** il sistema risponde 409

#### Scenario: Intervento già fatturato
- **WHEN** si cambia il listino di un Intervento con una fattura, anche in bozza
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si indica il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Officina
- **WHEN** un Operatore apre la commessa in Officina
- **THEN** la risposta non contiene listino né prezzi
