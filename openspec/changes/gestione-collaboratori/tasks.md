## 1. Backend: anagrafica

- [x] 1.1 Enum `RapportoPersona`, campi `Rapporto` e `SoggettoId` su `Dipendente`, `CollaboratoreId` su `CostoCommessa`, configurazione EF e migration `Collaboratori` (design D1, D4); test: la migration si applica, i CHECK rifiutano le combinazioni non valide, le persone esistenti restano Dipendente
- [x] 1.2 Creazione e modifica con `rapporto` e `soggettoId`, filtro dell'elenco e `rapporto` in `/dipendenti/nomi`; test: scenari di "Anagrafica dei collaboratori", compresi 400, 403, 404 e PUT senza `rapporto`
- [x] 1.3 Regole sul cambio di rapporto (D2); test: un caso per ogni motivo di 409 e la correzione permessa
- [x] 1.4 Fornitore collegato: `VerificaUtilizzo` e 409 se si toglie il ruolo (D8); test: scenari della spec `soggetti`

## 2. Backend: fuori dalle paghe

- [x] 2.1 Stipendi senza collaboratori, 400 sul salvataggio, 409 su `costo-effettivo`; test: scenari della spec `stipendi`
- [x] 2.2 Prospetto con `collaboratori` a parte ed Excel con i soli dipendenti; test: file e totali invariati con ore di un collaboratore nel mese
- [x] 2.3 Assenze: solo `Altro` per i collaboratori, da officina e da admin, in creazione e modifica; test: scenari della spec `assenze`
- [x] 2.4 Promemoria giornaliero e anomalia `GiornoSenzaOre` solo con un lavoro pianificato; test: collaboratore previsto e non previsto, dipendente invariato
- [x] 2.5 `collaboratore` in `/me` e nell'occupazione della pianificazione; test: valore presente e nessun importo nelle risposte all'Operatore

## 3. Backend: compensi

- [x] 3.1 Costi di commessa con `collaboratoreId` e fornitore impostato dal server; test: scenari di "Costi esterni", consuntivo chiuso compreso
- [x] 3.2 Regola "a corpo" nel `CaricatoreConsuntivo` per costo reale e standard, con `minutiACorpo`; test: esempio di D4, altra commessa, corpo eliminato, mese chiuso, cruscotto coerente con la scheda
- [x] 3.3 Ore a corpo escluse da ricavo stimato e fattura a consuntivo; test: la bozza dell'esempio ha una sola riga da 660,00 € e il ricavo stimato usa gli stessi criteri
- [x] 3.4 `CostoMancante` ignorato per le ore a corpo; test: chiusura riuscita senza tariffa, rifiutata se resta un'ora non a corpo
- [x] 3.5 `GET /admin/collaboratori/riepilogo` (D6); test: esempio da 380,00 €, nota di credito, tariffa mancante, due persone, intervallo non valido, 403 e 404

## 4. Frontend

- [x] 4.1 Modelli e servizi con i campi nuovi; verifica: `ng build` senza errori
- [x] 4.2 Scheda della persona: scelta del rapporto, ricerca o creazione rapida del fornitore, ruolo fisso, etichetta "Tariffa oraria concordata", costo effettivo nascosto; test Vitest sul cambio di rapporto
- [x] 4.3 Elenco: colonna e filtro Rapporto, voce di menu "Dipendenti e collaboratori"; verifica: test e2e sull'elenco filtrato
- [x] 4.4 Costi della commessa: "Compenso a corpo di" per le lavorazioni esterne, con avviso che le ore non genereranno altro costo; nel consuntivo le ore a corpo; test Vitest del form
- [x] 4.5 Ore del mese con i collaboratori in un blocco separato; Officina con la sola "Indisponibilità"; collaboratori riconoscibili in pianificazione; test Vitest delle due viste
- [x] 4.6 Pagina "Collaboratori" (solo Amministratore): intervallo di mesi, righe per fornitore, parziale segnalato, nota sui contributi in fattura, collegamento alle fatture del fornitore; test Vitest di dati, vuoto ed errore

## 5. Test di integrazione

- [x] 5.1 Playwright: crea il collaboratore, registra le ore, aggiungi il corpo, controlla consuntivo e riepilogo, verifica che manchi in Stipendi
- [x] 5.2 Playwright: il collaboratore accede all'Officina, registra ore e indisponibilità e non vede importi
- [x] 5.3 Suite complete di backend e frontend senza regressioni
