# preventivi Specification

## Purpose

Preventivi completi e rapidi: composizione, opzioni, calcolo dei totali, margine, revisioni e PDF conservato.

## Requirements

### Requirement: Composizione del preventivo
Amministratore e Ufficio MUST poter comporre un preventivo per un cliente o un potenziale, con
veicolo facoltativo, sezioni e righe di tipo articolo, manodopera, libera o nota. Numero e anno
SHALL essere assegnati dal sistema.

#### Scenario: Riga da articolo
- **WHEN** l'Ufficio aggiunge l'articolo "BAT-LI-100"
- **THEN** la riga riceve descrizione, unità, prezzo, costo e aliquota, modificabili solo in quel preventivo

#### Scenario: Riga da assieme
- **WHEN** si aggiunge un assieme con distinta attiva
- **THEN** la riga resta collegata a quella versione della distinta, anche se poi ne viene attivata un'altra

#### Scenario: Listino cambiato dopo
- **WHEN** il listino di un articolo aumenta dopo la creazione del preventivo
- **THEN** il preventivo mantiene il prezzo precedente

#### Scenario: Riferimenti di un'altra azienda
- **WHEN** si salva un preventivo con soggetto, veicolo o articolo di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Preventivo di un'altra azienda
- **WHEN** si apre il preventivo di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/preventivi`
- **THEN** il sistema risponde 403 e non riceve importi

### Requirement: Preventivo rapido
Il sistema SHALL offrire una modalità senza sezioni per i piccoli lavori, accettabile anche senza
passare dall'invio.

#### Scenario: Piccola manutenzione
- **WHEN** l'Ufficio crea un preventivo rapido con "Sostituzione pompa acqua", un articolo e un'ora di manodopera
- **THEN** il preventivo è completo e può essere accettato subito

### Requirement: Sezioni facoltative
Le sezioni facoltative SHALL comparire nel PDF con il loro importo ma MUST NOT entrare nel totale
finché non sono scelte.

#### Scenario: Opzione non scelta
- **WHEN** il preventivo ha una sezione facoltativa "Tendalino" da 650,00 €
- **THEN** il totale non la comprende e il PDF la mostra tra le opzioni

#### Scenario: Opzione scelta all'accettazione
- **WHEN** il cliente accetta scegliendo "Tendalino"
- **THEN** il totale accettato la comprende

### Requirement: Calcolo dei totali
Il sistema SHALL calcolare sul server importi di riga, sconti, imponibile e IVA per aliquota e
totale, arrotondando a 2 decimali.

#### Scenario: Due aliquote e sconto finale
- **WHEN** il preventivo ha 1.000,00 € al 22% e 200,00 € al 10% con sconto finale del 5%
- **THEN** gli imponibili sono 950,00 e 190,00, l'IVA 209,00 e 19,00, il totale 1.368,00 €

#### Scenario: Importi inviati dal client
- **WHEN** una richiesta contiene un totale diverso da quello calcolato
- **THEN** il sistema lo ignora e salva il proprio

### Requirement: Margine del preventivo
Il sistema SHALL mostrare ad Amministratore e Ufficio costo e margine previsti e SHALL segnalare
quando mancano dei costi.

#### Scenario: Costo mancante
- **WHEN** una riga non ha costo
- **THEN** il margine è indicato come non affidabile, con le righe da completare

#### Scenario: Documento per il cliente
- **WHEN** si genera il PDF
- **THEN** non contiene costi, margine né note interne

### Requirement: Stati e revisioni
Un preventivo SHALL essere modificabile solo in bozza. Per cambiare un preventivo inviato o
rifiutato SHALL essere creata una revisione con lo stesso numero.

#### Scenario: Modifica dopo l'invio
- **WHEN** si salva una modifica su un preventivo inviato
- **THEN** il sistema risponde 409

#### Scenario: Revisione
- **GIVEN** il preventivo 12/2027 è stato inviato
- **WHEN** l'Ufficio crea una revisione e la invia
- **THEN** esiste il 12/2027 rev. 1 inviato e l'originale risulta superato ma consultabile

#### Scenario: Accettazione da un potenziale
- **WHEN** si accetta il preventivo di un potenziale
- **THEN** il soggetto diventa cliente e il preventivo non è più modificabile

#### Scenario: Preventivo scaduto
- **WHEN** la validità di un preventivo inviato è passata
- **THEN** l'elenco lo mostra come scaduto e l'accettazione chiede una conferma esplicita

#### Scenario: Due persone sullo stesso preventivo
- **WHEN** una persona salva una bozza che un'altra ha modificato nel frattempo
- **THEN** il sistema risponde 409 e l'app propone di ricaricarla

### Requirement: PDF conservato
All'invio il sistema SHALL generare e conservare il PDF; gli scarichi successivi SHALL restituire
lo stesso file.

#### Scenario: Dati dell'azienda cambiati dopo
- **WHEN** dopo l'invio cambiano logo e indirizzo dell'azienda
- **THEN** il PDF già inviato resta identico

#### Scenario: Anteprima di una bozza
- **WHEN** si apre il PDF di una bozza
- **THEN** il documento riporta "BOZZA" e non viene conservato

### Requirement: Preventivo di variante
Amministratore e Ufficio MUST poter creare un preventivo legato a una commessa aperta. Cliente e
veicolo SHALL essere quelli della commessa e le righe MAY avere quantità negativa.

#### Scenario: Nuova variante
- **WHEN** l'Ufficio crea una variante della commessa 7/2027
- **THEN** si apre l'editor del preventivo con cliente e veicolo già impostati e non modificabili

#### Scenario: Quantità negativa
- **WHEN** nella variante si inserisce una riga con quantità -1
- **THEN** il suo importo è negativo e riduce il totale

#### Scenario: Quantità negativa in un preventivo normale
- **WHEN** si salva una quantità negativa in un preventivo che non è una variante
- **THEN** il sistema risponde 400

#### Scenario: Titolo del PDF
- **WHEN** si genera il PDF di una variante
- **THEN** il documento indica la commessa a cui si riferisce

#### Scenario: Commessa di un'altra azienda
- **WHEN** si crea una variante di una commessa di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore crea una variante
- **THEN** il sistema risponde 403

### Requirement: Listino del preventivo
Ogni preventivo SHALL avere un listino, oppure il prezzo base. L'app MUST proporre quello del cliente scelto e SHALL permettere di cambiarlo finché è in bozza. Il listino MUST NOT comparire nel PDF.

#### Scenario: Proposta dal cliente
- **WHEN** l'Ufficio crea un preventivo per un cliente con listino "Rivenditori"
- **THEN** il preventivo ha "Rivenditori"

#### Scenario: Scelta diversa
- **WHEN** l'Ufficio sceglie un altro listino o il prezzo base
- **THEN** il preventivo conserva la scelta, senza cambiare il listino del cliente

#### Scenario: Variante, revisione e copia
- **WHEN** si crea una variante di commessa, una revisione o una copia
- **THEN** il nuovo preventivo ha il listino dell'origine, con le stesse righe e gli stessi prezzi

#### Scenario: Preventivo non in bozza
- **WHEN** si cambia il listino di un preventivo inviato o accettato
- **THEN** il sistema risponde 409

#### Scenario: Listino di un'altra azienda
- **WHEN** si salva un preventivo con il listino di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Operatore
- **WHEN** un Operatore salva un preventivo
- **THEN** il sistema risponde 403 e non riceve importi

### Requirement: Ricalcolo al cambio di listino
Quando in una bozza cambia il listino, anche perché cambia il cliente, l'app MUST chiedere se ricalcolare. Il ricalcolo SHALL riprezzare le sole righe da articolo, mantenendo quantità e sconti.

#### Scenario: Ricalcolo confermato
- **GIVEN** una riga "BAT-LI-100" a 890,00 € ritoccata a 870,00 € con sconto 5%
- **WHEN** si passa a "Rivenditori" e si conferma
- **THEN** il prezzo è 820,00 €, lo sconto resta 5% e i totali sono ricalcolati

#### Scenario: Ricalcolo rifiutato
- **WHEN** si cambia listino senza ricalcolare
- **THEN** le righe esistenti mantengono i prezzi e quelle aggiunte dopo usano il nuovo listino

#### Scenario: Altre righe
- **WHEN** si ricalcola un preventivo con righe di manodopera e libere
- **THEN** quelle righe non cambiano

### Requirement: Invio del preventivo per email
Per un preventivo non in bozza, Amministratore e Ufficio MUST poterlo spedire dall'app con in allegato lo stesso PDF conservato, dopo aver visto e potuto modificare destinatario, oggetto e testo. Il sistema MUST NOT spedire senza una conferma esplicita e MUST aggiungere in CCN l'indirizzo configurato.

#### Scenario: Preventivo inviato
- **WHEN** l'Ufficio sceglie "Scrivi email" sul preventivo 12/2027 di un cliente con email e conferma
- **THEN** il cliente riceve l'email con il PDF identico a quello conservato, e il CCN configurato ne riceve copia

#### Scenario: Testo modificato
- **WHEN** l'Ufficio cambia destinatario, oggetto e testo prima di confermare
- **THEN** l'email parte con i valori modificati

#### Scenario: Cliente senza email
- **WHEN** si apre la finestra di invio per un cliente senza email valida
- **THEN** il destinatario è vuoto e senza un indirizzo valido l'invio è rifiutato con 400

#### Scenario: Preventivo in bozza
- **WHEN** si chiede di spedire un preventivo in bozza
- **THEN** il sistema risponde 409 e l'app non mostra "Scrivi email"

#### Scenario: Posta non configurata
- **WHEN** l'azienda non ha configurato la posta
- **THEN** l'app dice che va configurata nelle Impostazioni e l'invio risponde 409

#### Scenario: Server di posta in errore
- **WHEN** il server di posta rifiuta le credenziali o non risponde
- **THEN** l'app mostra un messaggio comprensibile e nessun invio viene registrato

#### Scenario: Preventivo di un'altra azienda
- **WHEN** si chiede di spedire un preventivo di un'altra azienda
- **THEN** il sistema risponde 404 e non spedisce nulla

#### Scenario: Operatore
- **WHEN** un Operatore chiede di spedire un preventivo
- **THEN** il sistema risponde 403 e non restituisce né il PDF né gli importi

### Requirement: Storico degli invii
Il sistema MUST registrare ogni invio riuscito sul preventivo, con data e ora, destinatario, oggetto e autore. Le registrazioni MUST NOT essere modificabili.

#### Scenario: Secondo invio
- **WHEN** lo stesso preventivo viene spedito due volte
- **THEN** la scheda mostra due invii, dal più recente

#### Scenario: Storico di un'altra azienda
- **WHEN** si chiede la scheda di un preventivo di un'altra azienda
- **THEN** il sistema risponde 404 e non mostra gli invii

#### Scenario: Operatore
- **WHEN** un Operatore chiede la scheda di un preventivo
- **THEN** il sistema risponde 403
