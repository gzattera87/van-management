# offline Specification

## Purpose
Usare l'app senza rete, ad esempio in un giardino senza copertura: consultare gli ultimi dati
sincronizzati e registrare interventi in una coda sul dispositivo, separata per azienda, che viene
inviata al ritorno della rete senza perdite né duplicati.

## Requirements

### Requirement: Consultazione senza rete
L'app SHALL aprirsi senza rete con la sessione esistente e SHALL mostrare cataloghi,
clienti e i propri interventi delle ultime 4 settimane dall'ultima sincronizzazione,
con l'indicazione dello stato offline e dell'ora dei dati.

#### Scenario: Apertura in un giardino senza copertura
- **WHEN** Luca apre l'app senza rete
- **THEN** vede la scheda Oggi con gli interventi salvati e la barra "Offline · dati del 09/12 alle 07:42"

### Requirement: Inserimento in coda
Senza rete, il salvataggio di un nuovo intervento SHALL aggiungerlo a una coda sul
dispositivo con una chiave univoca generata localmente; l'intervento SHALL comparire
nella scheda Oggi come "Da inviare" e contare nel totale ore del giorno.

#### Scenario: Salvataggio offline
- **WHEN** Luca salva un intervento senza rete
- **THEN** l'app conferma "Salvato sul telefono, verrà inviato appena c'è rete"
- **AND** la card mostra l'etichetta "Da inviare"

#### Scenario: Modifica in coda
- **WHEN** Luca modifica o elimina un intervento ancora in coda
- **THEN** la modifica avviene solo sul dispositivo

### Requirement: Invio automatico
L'app SHALL inviare la coda in ordine di inserimento al ritorno della rete, all'avvio
e con "Invia ora", e SHALL riprovare con attesa crescente in caso di errore di rete o 5xx.

#### Scenario: Ritorno della rete
- **WHEN** il telefono torna online con 3 interventi in coda
- **THEN** l'app li invia in ordine e al termine mostra "3 interventi inviati"

#### Scenario: Risposta persa
- **WHEN** il server salva un intervento ma la risposta non arriva e l'app lo reinvia
- **THEN** il server riconosce la chiave e restituisce l'intervento già salvato senza duplicarlo

### Requirement: Interventi rifiutati
Un intervento rifiutato con errore 4xx SHALL restare in coda come "Da correggere"
con il messaggio del server, modificabile e rinviabile oppure scartabile; gli
interventi successivi nella coda SHALL essere inviati comunque.

#### Scenario: Mese passato in verifica
- **WHEN** un intervento in coda riguarda un mese messo in verifica nel frattempo
- **THEN** l'intervento resta "Da correggere" con "Il mese è in verifica: chiedi all'amministratore"

### Requirement: Coda separata per azienda
Cache e coda SHALL essere separate per azienda; ogni intervento in coda SHALL
essere inviato alla rotta dell'azienda in cui è stato creato, anche se nel
frattempo l'utente ha cambiato azienda corrente.

#### Scenario: Cambio azienda con interventi in coda
- **WHEN** un utente salva offline un intervento nell'azienda A e poi passa all'azienda B
- **THEN** l'intervento viene inviato a `/api/v1/aziende/{idA}/interventi` al ritorno della rete
- **AND** non compare nella scheda Oggi dell'azienda B

### Requirement: Logout con coda non vuota
L'app MUST chiedere conferma prima del logout se ci sono interventi non inviati.

#### Scenario: Uscita con interventi in coda
- **WHEN** Luca sceglie "Esci" con 2 interventi in coda (in qualunque azienda)
- **THEN** l'app avvisa "2 interventi non ancora inviati andranno persi" con Annulla ed Esci comunque
