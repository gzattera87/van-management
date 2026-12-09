## 1. Backend
- [x] 1.1 Query andamento mensile (chiusi da `ReportClienteMese`, aperti dagli interventi)
- [x] 1.2 Query clienti con €/ora, attività, dipendenti con margine, trasferte, attrezzature
- [x] 1.3 Endpoint `/admin/dashboard/*`

## 2. Frontend
- [x] 2.1 Scheda Dashboard con selettore intervallo e card KPI
- [x] 2.2 Grafico andamento mensile con anno precedente
- [x] 2.3 Tabelle ordinabili

## 3. Test
- [x] 3.1 Coerenza: somma andamento = somma riepiloghi mensili
- [x] 3.2 Margine con dipendenti senza costo interno e percentuale coperta
- [x] 3.3 Operatore → 403
- [x] 3.4 Isolamento: indicatori calcolati solo sull'azienda corrente
