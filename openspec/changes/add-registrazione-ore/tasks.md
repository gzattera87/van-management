## 1. Backend

- [x] 1.1 Entità e migration `Ore`
- [x] 1.2 Registrazione, modifica, eliminazione delle proprie ore, con idempotenza
- [x] 1.3 Ore per conto di altri e consultazione dell'Amministratore
- [x] 1.4 Effetti su stato di commessa e fase
- [x] 1.5 Assenze, con periodi di più giorni ed esclusione dei festivi
- [x] 1.6 Periodi: stati, registro, blocchi di modifica
- [x] 1.7 Anomalie e chiusura con costo congelato
- [x] 1.8 Prospetto ore ed Excel
- [x] 1.9 Ore nella scheda commessa, senza costi

## 2. Frontend

- [x] 2.1 Scheda Oggi e modulo di registrazione rapida
- [x] 2.2 Storico personale e assenze
- [x] 2.3 Archivio locale, coda, barra di stato, invio automatico
- [x] 2.4 Uscita con coda non vuota
- [x] 2.5 Gestione: ore del mese, anomalie, chiusura, prospetto
- [x] 2.6 Ore per fase nella scheda commessa

## 3. Test

- [x] 3.1 Limiti giornalieri, data futura, passo delle durate
- [x] 3.2 Operatore: solo le proprie ore; campo dipendente ignorato
- [x] 3.3 Mese: matrice stato × ruolo × operazione
- [x] 3.4 Costo congelato alla chiusura, svuotato alla riapertura
- [x] 3.5 Tipo di assenza nascosto all'Ufficio
- [x] 3.6 Invio ripetuto con la stessa chiave
- [x] 3.7 Isolamento tra aziende
- [x] 3.8 e2e: registrazione senza rete e invio al ritorno
