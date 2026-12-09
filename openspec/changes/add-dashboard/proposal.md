## Why

Con mesi di dati registrati il titolare può rispondere a domande che oggi restano
senza risposta: quali clienti rendono di più per ora lavorata, quali attività
occupano la squadra, quanto pesano le trasferte, se un'attrezzatura costosa viene
usata abbastanza da giustificarla.

## What Changes

Scheda "Dashboard" solo per l'Amministratore, con un intervallo di mesi (default
ultimi 12) e:
- fatturato (imponibile) e ore per mese, con confronto sullo stesso mese dell'anno prima;
- clienti per imponibile e per **€/ora** (imponibile ÷ ore lavorate);
- ore per tipo di attività e per dipendente;
- **margine sulla manodopera**: imponibile manodopera − ore × CostoInternoOrario
  (per i dipendenti che lo hanno impostato);
- peso delle trasferte sul totale e km percorsi;
- utilizzo delle attrezzature (ore o unità e importo addebitato).

## Capabilities

### New Capabilities
- `dashboard`: indicatori aggregati per l'amministratore.

### Modified Capabilities
Nessuna.

## Impact
- Nessuna tabella nuova: query aggregate su interventi e `ReportClienteMese`.
- Grafici nel frontend con una libreria leggera (es. Chart.js via `ng2-charts`).
