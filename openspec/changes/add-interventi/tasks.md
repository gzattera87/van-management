## 1. Backend — modello e calcolo

- [x] 1.1 Entità `Intervento`, `RigaAttivita`, `UtilizzoAttrezzatura`
- [x] 1.2 Migration `Interventi` con FK composite (AziendaId, …) e indici
- [x] 1.3 `CalcolatoreImporti` puro in Domain con `ListinoCorrente`
- [x] 1.4 Caricamento del listino per richiesta (`ListinoProvider`)
- [x] 1.5 `IStatoPeriodo` (sempre aperto) e implementazione di `IVerificaUtilizzo`

## 2. Backend — endpoint

- [x] 2.1 Validatore intervento: attività ≥ 1, minuti multipli del passo, quantità > 0, anagrafiche attive, coerenza indirizzo/cliente, data non futura, limite 16 h/giorno
- [x] 2.2 Endpoint operatore CRUD con forzatura del DipendenteId e DTO senza importi
- [x] 2.3 Riepilogo mensile dell'operatore
- [x] 2.4 Endpoint admin con filtri, paginazione, totali, anomalie (`DistanzaMancante`)
- [x] 2.5 Avviso "oltre 10 ore" nella risposta
- [x] 2.6 Aggiornamento interventi nell'unione clienti

## 3. Frontend

- [x] 3.1 `InterventiService` (operatore) e `AdminInterventiService`
- [x] 3.2 Scheda Oggi: selettore data, card, totale ore, FAB
- [x] 3.3 Modulo intervento: cliente e indirizzo
- [x] 3.4 Modulo intervento: righe attività con stepper durata
- [x] 3.5 Modulo intervento: attrezzature con quantità proposta, mezzo, sezione Altro
- [x] 3.6 Modifica ed eliminazione con conferma; gestione 409 mese chiuso
- [x] 3.7 Scheda Storico con calendario mensile
- [x] 3.8 Admin: elenco interventi del mese con filtri e importi

## 4. Test

- [x] 4.1 `CalcolatoreImporti`: casi tabellari (tariffa dipendente/attività, orario/unitario, A/R, km manuali, senza mezzo, no addebito, distanza mancante, arrotondamenti)
- [x] 4.2 Operatore: intervento altrui → 404; dipendenteId altrui ignorato
- [x] 4.3 JSON operatore senza campi di prezzo o importo
- [x] 4.4 Validazioni 400 (nessuna attività, passo, indirizzo di altro cliente, anagrafica disattivata, data futura, 16 h)
- [x] 4.5 Importi inviati dal client ignorati
- [x] 4.6 Cancellazione di anagrafiche usate → disattivazione
- [x] 4.7 Admin crea per un dipendente: CreatoDaId = admin
- [x] 4.9 Isolamento: interventi e riferimenti di un'altra azienda → 404/400 (helper "due aziende")
- [x] 4.8 e2e: inserimento completo da smartphone (viewport 390×844)
