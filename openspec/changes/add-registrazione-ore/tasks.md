## 1. Backend

- [ ] 1.1 Entità e migration `Ore`
- [ ] 1.2 Registrazione, modifica, eliminazione delle proprie ore, con idempotenza
- [ ] 1.3 Ore per conto di altri e consultazione dell'Amministratore
- [ ] 1.4 Effetti su stato di commessa e fase
- [ ] 1.5 Assenze, con periodi di più giorni ed esclusione dei festivi
- [ ] 1.6 Periodi: stati, registro, blocchi di modifica
- [ ] 1.7 Anomalie e chiusura con costo congelato
- [ ] 1.8 Prospetto ore ed Excel
- [ ] 1.9 Ore nella scheda commessa, senza costi

## 2. Frontend

- [ ] 2.1 Scheda Oggi e modulo di registrazione rapida
- [ ] 2.2 Storico personale e assenze
- [ ] 2.3 Archivio locale, coda, barra di stato, invio automatico
- [ ] 2.4 Uscita con coda non vuota
- [ ] 2.5 Gestione: ore del mese, anomalie, chiusura, prospetto
- [ ] 2.6 Ore per fase nella scheda commessa

## 3. Test

- [ ] 3.1 Limiti giornalieri, data futura, passo delle durate
- [ ] 3.2 Operatore: solo le proprie ore; campo dipendente ignorato
- [ ] 3.3 Mese: matrice stato × ruolo × operazione
- [ ] 3.4 Costo congelato alla chiusura, svuotato alla riapertura
- [ ] 3.5 Tipo di assenza nascosto all'Ufficio
- [ ] 3.6 Invio ripetuto con la stessa chiave
- [ ] 3.7 Isolamento tra aziende
- [ ] 3.8 e2e: registrazione senza rete e invio al ritorno
