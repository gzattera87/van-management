# Tasks

## 1. Backend: anagrafiche e calcolo

- [x] 1.1 Creare il branch `condizioni-pagamento` e spostarsi su di esso; verificare con `git branch --show-current`
- [x] 1.2 `CalcolatoreScadenze` nel dominio (design D2); test unitari: esempi della spec, 31 gennaio, anno bisestile, 45 giorni fine mese, totale di 0,05 € in dieci rate senza importi negativi
- [x] 1.3 `CodiciPagamento` con i codici MP01-MP23; test: l'elenco coincide con quello dello schema XSD
- [x] 1.4 Entità, configurazione EF e migration `CondizioniPagamento` (D1, Migration Plan); test su Postgres: CHECK, una sola predefinita, FK che rifiuta un'altra azienda, conversione di 0, 30, 60 e 45 giorni, fatture esistenti collegate alla modalità giusta, migration inversa
- [x] 1.5 Dati iniziali in `DatiInizialiAzienda` e nell'infrastruttura di test; test: azienda nuova con predefinite, seconda esecuzione senza duplicati
- [x] 1.6 Endpoint delle condizioni, compreso l'esempio; test: scenari di `condizioni-pagamento` (400, 403, 404, 409, rate bloccate)
- [x] 1.7 Endpoint delle modalità; test: scenari di `modalita-pagamento`
- [x] 1.8 `VerificaUtilizzo` per i due nuovi tipi; test: disattivazione se usate da soggetto, preventivo o fattura

## 2. Backend: soggetti e documenti

- [x] 2.1 I quattro riferimenti sul soggetto con validazione; test: scenari della spec `soggetti`
- [x] 2.2 Servizio `PagamentoProposto` (D3); test: ogni passaggio della catena, valori disattivati compresi
- [x] 2.3 Preventivi: salvataggio, scheda, variante, revisione, copia e PDF; test: scenari della spec `preventivi`
- [x] 2.4 Fatture libere, da commessa, a consuntivo e note di credito, senza più "MP05" fisso; test: scenari di "Pagamento nella fattura" e richiesta senza i campi nuovi
- [x] 2.5 `scadenzeProposte` nella scheda ed emissione con le rate; test: 957,60 € in due rate, scadenze a mano, somma errata
- [x] 2.6 XML e PDF con nome della modalità e più scadenze; test: XML valido sullo schema con TP01 e MP12, PDF senza codice
- [x] 2.7 Fatture ricevute: `ScadenzeDalFile` e condizione del fornitore; test: scenari della spec `fatture-fornitori`, TD04 compresa
- [x] 2.8 Scadenzario: `modalita`, `metodoProposto` e filtro; test: scenari della spec `scadenzario`
- [x] 2.9 Togliere `giorniPagamento` dalle Impostazioni e aggiornare `FattureTests`; verifica: nessun riferimento residuo a `GiorniPagamento` fuori dalle migration

## 3. Frontend

- [x] 3.1 Modelli, servizio e rotte; verifica: `ng build` senza errori
- [x] 3.2 Pagine delle condizioni con editor delle rate, totale delle percentuali ed esempio di scadenze; voce in Configurazione; test Vitest: somma diversa da 100, sola lettura per l'Ufficio
- [x] 3.3 Pagine delle modalità; voce in Configurazione; test Vitest: codice scelto da un elenco con descrizione
- [x] 3.4 Componente di scelta di condizione e modalità, con il valore disattivato ancora visibile; test Vitest
- [x] 3.5 Scheda del soggetto: gruppi "Vendita" e "Acquisto" secondo i ruoli; test Vitest
- [x] 3.6 Preventivo nuovo ed editor: proposta dal cliente e "Altri accordi sul pagamento"; test Vitest
- [x] 3.7 Fattura: scelte, scadenze proposte, "Modifica scadenze" con controllo della somma e scarto della modifica quando cambia il totale; test Vitest
- [x] 3.8 Fatture dei fornitori e scadenzario: scadenze calcolate segnalate nell'anteprima, modalità, filtro e metodo proposto; test Vitest
- [x] 3.9 Impostazioni: al posto dei giorni, il collegamento alle condizioni; test Vitest

## 4. Test di integrazione

- [x] 4.1 Playwright: condizione a due rate, cliente, preventivo accettato, saldo emesso con due scadenze, incasso con il metodo proposto
- [ ] 4.2 Suite complete di backend e frontend, lint e `openspec validate condizioni-pagamento --strict` senza errori
