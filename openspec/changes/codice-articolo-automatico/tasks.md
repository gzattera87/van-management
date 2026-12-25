## 1. Backend: categorie e prefisso

- [x] 1.1 Verificare che `price-lists` sia archiviata e unita; creare il branch `codice-articolo-automatico` e spostarsi su di esso
- [x] 1.2 `CodiceArticolo` in Domain (formato del prefisso, `Componi`); verifica: test su `1`, `9999999999`, prefissi validi e non validi
- [x] 1.3 `Prefisso` e `UltimoNumero` in `CategoriaArticolo`, configurazione EF e migration `CodiceArticoloAutomatico` con valorizzazione delle esistenti (design D1, D7); verifica: test della migration con nomi simili, accentati e senza lettere
- [x] 1.4 `prefisso` e `prefissoModificabile` in DTO, richiesta, validatore ed endpoint delle categorie; conflitti distinti per nome e prefisso, blocco se già usato (D5, D6); verifica: test xUnit di ogni scenario, compresi concorrenza, isolamento tra aziende e 403

## 2. Backend: codice automatico

- [x] 2.1 `CodiciArticolo.AssegnaAsync` in Infrastructure (D4); verifica: test su blocco di numeri, salto dei codici esistenti, numeratore esaurito, errore fuori transazione
- [x] 2.2 Togliere `Codice` da `ArticoloRequest`, categoria obbligatoria, assegnazione in transazione dopo le verifiche; verifica: test xUnit degli scenari di "Codice articolo automatico" e "Anagrafica degli articoli"
- [x] 2.3 Helper di test unico per creare categoria e articolo; adeguare i test esistenti; verifica: `dotnet test` verde

- [x] 2.4 `GET /articoli/simili` (design D11); verifica: test xUnit degli scenari di "Segnalazione di articoli simili", compresi caratteri jolly di LIKE nel testo, accenti, isolamento tra aziende e 403

## 3. Backend: importazioni

- [x] 3.1 `Contesto` in `ITracciato` e in `MotoreImportazione.Stati`; verifica: i test degli altri tracciati passano invariati
- [x] 3.2 `TracciatoCategorie` con Prefisso e superiore nel file (D8); verifica: test xUnit di ogni scenario
- [x] 3.3 `TracciatoArticoli` senza Codice, categoria obbligatoria ed esistente, nessun "Già presente", codici in blocco (D9); togliere `AssicuraAsync`; aggiornare le istruzioni del modello; verifica: test xUnit di ogni scenario

## 4. Frontend

- [x] 4.1 Modelli e servizi: `ArticoloInput` senza `codice`, `prefisso` nelle categorie; verifica: compilazione e lint
- [x] 4.2 Pagina categorie: campo Prefisso, sola lettura se usato, prefisso nell'elenco, "Riattiva" (D10); verifica: test Vitest
- [x] 4.3 Scheda articolo: nota in creazione, codice in sola lettura, categoria obbligatoria; verifica: test Vitest su creazione, modifica e aggiornamento di costo e prezzo
- [x] 4.4 Componente degli articoli simili nella scheda, solo in creazione, con attesa di 300 ms (D11); verifica: test Vitest su risposta in ritardo, errore della ricerca, salvataggio senza conferme
- [x] 4.5 Importazione di categorie e articoli: testi e test di `importazione.page` aggiornati
- [x] 4.6 Controllare i codici di 16 caratteri negli elenchi, su tablet e nei PDF che li stampano

## 5. Convertitore da Odoo

- [x] 5.1 `converti.py`: generare `categorie` (Categoria, Prefisso) dai nomi di Odoo, superiori comprese, con i prefissi presi da `mappa.json` (sezione `prefissi`) e un errore chiaro per quelli mancanti
- [x] 5.2 `converti.py`: articoli senza Codice; categoria predefinita da `mappa.json` per chi non ne ha; il riferimento interno di Odoo, se c'è, nella descrizione estesa
- [x] 5.3 Togliere il file delle giacenze, che richiede codici noti solo dopo l'importazione: si usa il modello dell'app; aggiornare `LEGGIMI.md`

## 6. Verifica d'insieme

- [x] 6.1 e2e Playwright: categoria con prefisso, due articoli con codici consecutivi, articolo simile segnalato, prefisso bloccato, importazione di categorie e articoli; adeguare gli e2e esistenti
- [ ] 6.2 `dotnet test`, test Angular, lint, e2e e `openspec validate codice-articolo-automatico --strict` senza errori
