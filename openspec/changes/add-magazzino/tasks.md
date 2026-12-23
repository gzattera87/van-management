## 1. Backend

- [x] 1.1 Entità e migration `Magazzino`
- [x] 1.2 `CostoMedio` puro
- [x] 1.3 Servizio unico che registra i movimenti, con blocco del saldo
- [x] 1.4 Carichi, rettifiche, storni
- [x] 1.5 Prelievi e resi su commessa, idempotenti
- [x] 1.6 Impegnato, disponibile, sotto scorta, negativi
- [x] 1.7 Materiali della commessa e ricerca articoli per tutti i ruoli, senza costi
- [x] 1.8 Tracciato `giacenze`
- [x] 1.9 Valore a una data ed Excel
- [x] 1.10 Estendere `VerificaUtilizzo`; impedire di togliere `GestitoAMagazzino` con giacenza diversa da 0

## 2. Frontend

- [x] 2.1 Pagina Magazzino con filtri ed evidenza di negativi e sotto scorta
- [x] 2.2 Scheda articolo: giacenza, impegni per commessa, movimenti
- [x] 2.3 Carico e rettifica
- [x] 2.4 Materiali nella scheda commessa: previsto, prelevato, mancante
- [x] 2.5 Officina: prelievo dai previsti e materiale extra, con coda senza rete
- [x] 2.6 Inventario da Excel

## 3. Test

- [x] 3.1 Esempio numerico del design D2, giacenza zero e negativa
- [x] 3.2 Giacenza uguale alla somma dei movimenti dopo una sequenza casuale
- [x] 3.3 Prelievi contemporanei sullo stesso articolo
- [x] 3.4 Storno di un carico e doppio storno → 409
- [x] 3.5 Impegnato con prelievi parziali, resi e varianti negative
- [x] 3.6 Nessun costo nelle risposte per l'Operatore
- [x] 3.7 Isolamento tra aziende
- [x] 3.8 e2e: prelievo dall'officina visibile nella scheda commessa
