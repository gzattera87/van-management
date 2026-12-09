## 1. Backend
- [x] 1.1 Entità `ContrattoCanone`, `ContrattoCanoneAttivita`; colonne su `ReportClienteMese`; migration `Canoni` con `btree_gist`
- [x] 1.2 CRUD contratti con verifica di sovrapposizione
- [x] 1.3 `ReportClienteBuilder`: canone, extra, valore compreso; clienti a canone senza interventi
- [x] 1.4 Modifica del canone del mese prima della chiusura
- [x] 1.5 PDF ed Excel con sezione canone/extra, valore compreso escluso dal PDF

## 2. Frontend
- [x] 2.1 Sezione Canone nel dettaglio cliente
- [x] 2.2 Riepilogo del mese con badge canone e indicatore consuntivo oltre il canone
- [x] 2.3 Modifica dell'importo del canone nel report

## 3. Test
- [x] 3.1 Sovrapposizione → 409
- [x] 3.2 Calcolo imponibile con attività comprese/non comprese e flag
- [x] 3.3 Mese senza interventi con canone attivo
- [x] 3.4 PDF senza valore a consuntivo compreso
- [x] 3.5 Isolamento: contratti e attività comprese limitati all'azienda corrente
