## 1. Backend

- [ ] 1.1 Entità e migration `Magazzino`
- [ ] 1.2 `CostoMedio` puro
- [ ] 1.3 Servizio unico che registra i movimenti, con blocco del saldo
- [ ] 1.4 Carichi, rettifiche, storni
- [ ] 1.5 Prelievi e resi su commessa, idempotenti
- [ ] 1.6 Impegnato, disponibile, sotto scorta, negativi
- [ ] 1.7 Materiali della commessa e ricerca articoli per tutti i ruoli, senza costi
- [ ] 1.8 Tracciato `giacenze`
- [ ] 1.9 Valore a una data ed Excel
- [ ] 1.10 Estendere `VerificaUtilizzo`; impedire di togliere `GestitoAMagazzino` con giacenza diversa da 0

## 2. Frontend

- [ ] 2.1 Pagina Magazzino con filtri ed evidenza di negativi e sotto scorta
- [ ] 2.2 Scheda articolo: giacenza, impegni per commessa, movimenti
- [ ] 2.3 Carico e rettifica
- [ ] 2.4 Materiali nella scheda commessa: previsto, prelevato, mancante
- [ ] 2.5 Officina: prelievo dai previsti e materiale extra, con coda senza rete
- [ ] 2.6 Inventario da Excel

## 3. Test

- [ ] 3.1 Esempio numerico del design D2, giacenza zero e negativa
- [ ] 3.2 Giacenza uguale alla somma dei movimenti dopo una sequenza casuale
- [ ] 3.3 Prelievi contemporanei sullo stesso articolo
- [ ] 3.4 Storno di un carico e doppio storno → 409
- [ ] 3.5 Impegnato con prelievi parziali, resi e varianti negative
- [ ] 3.6 Nessun costo nelle risposte per l'Operatore
- [ ] 3.7 Isolamento tra aziende
- [ ] 3.8 e2e: prelievo dall'officina visibile nella scheda commessa
