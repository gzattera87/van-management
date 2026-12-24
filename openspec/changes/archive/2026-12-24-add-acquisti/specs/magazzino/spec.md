## ADDED Requirements

### Requirement: Quantità in arrivo
Le giacenze SHALL mostrare la quantità ordinata e non ancora ricevuta, con la prima consegna prevista.

#### Scenario: Ordine inviato
- **WHEN** c'è un ordine inviato per 4 batterie, con 1 già arrivata
- **THEN** l'articolo mostra 3 in arrivo

#### Scenario: Ordine in bozza
- **WHEN** l'ordine è ancora in bozza
- **THEN** le quantità non risultano in arrivo
