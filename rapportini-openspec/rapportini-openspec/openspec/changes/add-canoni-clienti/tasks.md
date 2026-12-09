## 1. Backend
- [ ] 1.1 Entità `ContrattoCanone`, `ContrattoCanoneAttivita`; colonne su `ReportClienteMese`; migration `Canoni` con `btree_gist`
- [ ] 1.2 CRUD contratti con verifica di sovrapposizione
- [ ] 1.3 `ReportClienteBuilder`: canone, extra, valore compreso; clienti a canone senza interventi
- [ ] 1.4 Modifica del canone del mese prima della chiusura
- [ ] 1.5 PDF ed Excel con sezione canone/extra, valore compreso escluso dal PDF

## 2. Frontend
- [ ] 2.1 Sezione Canone nel dettaglio cliente
- [ ] 2.2 Riepilogo del mese con badge canone e indicatore consuntivo oltre il canone
- [ ] 2.3 Modifica dell'importo del canone nel report

## 3. Test
- [ ] 3.1 Sovrapposizione → 409
- [ ] 3.2 Calcolo imponibile con attività comprese/non comprese e flag
- [ ] 3.3 Mese senza interventi con canone attivo
- [ ] 3.4 PDF senza valore a consuntivo compreso
- [ ] 3.5 Isolamento: contratti e attività comprese limitati all'azienda corrente
