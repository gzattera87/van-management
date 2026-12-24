# magazzino Specification

## Purpose

Movimenti, giacenze, costo medio ponderato e inventario degli articoli gestiti a magazzino.

## Requirements

### Requirement: Movimenti immutabili
Ogni variazione di giacenza SHALL essere un movimento con autore e data. Un movimento MUST NOT essere modificato né eliminato:
si corregge con uno storno.

#### Scenario: Carico
- **WHEN** l'Ufficio carica 2 batterie a 640,00 €
- **THEN** la giacenza aumenta di 2 e il movimento riporta autore, data e costo

#### Scenario: Storno
- **WHEN** si storna un carico errato
- **THEN** nasce un movimento opposto e la giacenza torna al valore precedente

#### Scenario: Doppio storno
- **WHEN** si storna un movimento già stornato
- **THEN** il sistema risponde 409

#### Scenario: Rettifica senza causale
- **WHEN** si registra una rettifica senza causale
- **THEN** il sistema risponde 400

#### Scenario: Articolo non gestito a magazzino
- **WHEN** si registra un movimento per un articolo non gestito a magazzino
- **THEN** il sistema risponde 400

#### Scenario: Permessi e isolamento
- **WHEN** un Operatore registra un carico, oppure si usa un articolo di un'altra azienda
- **THEN** il sistema risponde rispettivamente 403 e 400

### Requirement: Costo medio ponderato
I carichi SHALL aggiornare il costo medio; prelievi e rettifiche SHALL usare quello corrente senza cambiarlo.

#### Scenario: Secondo carico a prezzo diverso
- **GIVEN** 4 batterie a costo medio 610,00 €
- **WHEN** se ne caricano 2 a 640,00 €
- **THEN** il costo medio è 620,00 €

#### Scenario: Carico con giacenza a zero
- **WHEN** la giacenza è zero o negativa e si carica a 640,00 €
- **THEN** il costo medio diventa 640,00 €

### Requirement: Giacenza, impegnato e disponibile
Il sistema SHALL mostrare per ogni articolo giacenza, quantità impegnata dalle commesse aperte e disponibile, ed evidenziare gli
articoli sotto scorta o in negativo.

#### Scenario: Materiale impegnato
- **GIVEN** 6 batterie a magazzino e una commessa aperta che ne prevede 2 e ne ha prelevata 1
- **WHEN** l'Ufficio apre l'articolo
- **THEN** vede giacenza 6, impegnato 1, disponibile 5

#### Scenario: Commessa completata
- **WHEN** la commessa passa a Completata
- **THEN** il materiale non prelevato non è più impegnato

### Requirement: Inventario da Excel
Amministratore e Ufficio MUST poter importare le quantità contate; il sistema SHALL generare i carichi iniziali o le rettifiche
necessarie.

#### Scenario: Primo inventario
- **WHEN** si importa una quantità di 4 per un articolo senza movimenti
- **THEN** nasce un carico "Inventario iniziale" da 4

#### Scenario: Inventario periodico
- **WHEN** la giacenza è 6 e la quantità contata è 5
- **THEN** l'anteprima mostra -1 e la conferma crea una rettifica di -1

### Requirement: Valore del magazzino
Il sistema SHALL calcolare quantità e valore del magazzino a una data ed esportarli in Excel.

#### Scenario: Valore al 31 dicembre
- **WHEN** a gennaio l'Ufficio chiede il valore al 31/12
- **THEN** il risultato non comprende i movimenti di gennaio

### Requirement: Quantità in arrivo
Le giacenze SHALL mostrare la quantità ordinata e non ancora ricevuta, con la prima consegna prevista.

#### Scenario: Ordine inviato
- **WHEN** c'è un ordine inviato per 4 batterie, con 1 già arrivata
- **THEN** l'articolo mostra 3 in arrivo

#### Scenario: Ordine in bozza
- **WHEN** l'ordine è ancora in bozza
- **THEN** le quantità non risultano in arrivo
