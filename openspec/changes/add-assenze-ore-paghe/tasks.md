## 1. Backend

- [ ] 1.1 Entità `Assenza`, enum `TipoAssenza`, `OreGiornata` nelle impostazioni; migration `Assenze`
- [ ] 1.2 Endpoint operatore e admin con regole di stato del mese; intervallo di più giorni (lun-ven, no festivi)
- [ ] 1.3 Avviso su intervento in giorno con assenza a giornata intera
- [ ] 1.4 GiornoSenzaOre tiene conto delle assenze
- [ ] 1.5 Prospetto ore ed export Excel

## 2. Frontend

- [ ] 2.1 Modulo assenza e voce nel menu "+"
- [ ] 2.2 Card assenza in Oggi e colori nello Storico
- [ ] 2.3 Tab "Ore" nella scheda Mese con export

## 3. Test

- [ ] 3.1 Assenza altrui → 404; regole di stato del mese
- [ ] 3.2 Intervallo ferie salta weekend e festivi
- [ ] 3.3 GiornoSenzaOre con ferie (no) e con solo permesso (sì)
- [ ] 3.5 Isolamento: assenze e prospetto limitati all'azienda corrente
- [ ] 3.4 Prospetto: totali coerenti con interventi e assenze; export senza importi
