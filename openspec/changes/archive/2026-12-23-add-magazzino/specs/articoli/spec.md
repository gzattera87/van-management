## ADDED Requirements

### Requirement: Costo aggiornato dai carichi
Per gli articoli gestiti a magazzino il costo SHALL diventare il costo medio ponderato dopo ogni carico. Distinte e preventivi
nuovi SHALL usare il valore aggiornato; i documenti esistenti MUST NOT cambiare.

#### Scenario: Carico a un prezzo più alto
- **WHEN** un carico porta il costo medio da 610,00 € a 620,00 €
- **THEN** l'articolo mostra costo 620,00 € e i preventivi già creati mantengono 610,00 €

#### Scenario: Disattivare la gestione a magazzino
- **WHEN** si toglie la gestione a magazzino a un articolo con giacenza diversa da zero
- **THEN** il sistema risponde 409
