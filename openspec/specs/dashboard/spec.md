# dashboard Specification

## Purpose

Indicatori aggregati per l'Amministratore su un intervallo di mesi: andamento di imponibile e ore con l'anno precedente, resa dei clienti (€/ora), ore per attività e dipendente, margine sulla manodopera, trasferte e utilizzo delle attrezzature.

## Requirements

### Requirement: Indicatori per periodo
L'Amministratore MUST poter consultare, per un intervallo di mesi, imponibile e ore
per mese, classifica dei clienti per imponibile e per €/ora, ore per attività e per
dipendente, incidenza delle trasferte e km, utilizzo delle attrezzature. I mesi
chiusi SHALL usare i totali salvati alla chiusura, quelli aperti i valori correnti
segnalati come provvisori.

#### Scenario: Ultimi 12 mesi
- **WHEN** l'Amministratore apre la Dashboard
- **THEN** vede gli indicatori degli ultimi 12 mesi con il mese corrente marcato "provvisorio"

#### Scenario: €/ora per cliente
- **WHEN** un cliente ha imponibile 1.200,00 e 40 ore nel periodo
- **THEN** la classifica mostra 30,00 €/h per quel cliente

#### Scenario: Solo l'azienda corrente
- **WHEN** l'Amministratore di A apre la Dashboard
- **THEN** tutti gli indicatori considerano solo i dati dell'azienda A

#### Scenario: Operatore
- **WHEN** un Operatore chiama un endpoint `/api/v1/aziende/{aziendaId}/admin/dashboard/*`
- **THEN** il sistema risponde 403

### Requirement: Margine sulla manodopera
Il sistema SHALL calcolare il margine sulla manodopera come importo manodopera meno
minuti/60 × CostoInternoOrario del dipendente, solo per i dipendenti con
CostoInternoOrario valorizzato, indicando la quota di ore esclusa dal calcolo.

#### Scenario: Costo interno mancante
- **WHEN** un dipendente non ha CostoInternoOrario
- **THEN** le sue ore sono escluse dal margine e la dashboard mostra "Margine calcolato sul 78% delle ore"
