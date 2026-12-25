## 1. Backend: modello e anagrafica listini

- [x] 1.1 Creare il branch `price-lists` e spostarsi su di esso; verificare con `git branch --show-current`
- [x] 1.2 Entità, configurazione EF e migration `Listini` (design D1), aggiungendo `RigheFattura.ArticoloId` a `VerificaUtilizzo`; test della migration: applicata su Postgres, unicità del nome, FK composita che rifiuta il listino di un'altra azienda, documenti esistenti con `ListinoId` NULL
- [x] 1.3 Endpoint CRUD `/gestione/listini` con disattivazione se usato; test per scenari di `listini` (409, 404, 403, 204)
- [x] 1.4 Endpoint dei prezzi del listino; test: impostare, togliere, negativo, articolo di altra azienda, Operatore
- [x] 1.5 Servizio `PrezziVendita` (design D2) e `listinoId` in `/articoli/cerca` e `/preventivi/riga`; test: prezzo nel listino, ripiego sul prezzo base, manodopera invariata

## 2. Backend: clienti e documenti

- [x] 2.1 `listinoId` sui soggetti con validazione comune (design D3); test: altra azienda 400, listino disattivato
- [x] 2.2 Preventivi: `listinoId` in salvataggio e scheda, copia in variante, revisione e copia, `ricalcolaPrezzi`; test degli scenari di `preventivi`, compreso che il PDF non riporta il listino
- [x] 2.3 Commesse: listino ereditato dal preventivo o indicato per l'Intervento, blocchi 409; test degli scenari di `commesse`, compresa l'assenza del campo in Officina
- [x] 2.4 Fatture libere: `listinoId`, `ArticoloId` salvato sulle righe, prezzo dal listino, `ricalcolaPrezzi`; test degli scenari di `fatture`
- [x] 2.5 Acconto, saldo e nota di credito: copia del listino e rifiuto di modifiche; test: saldo con listino cambiato dopo l'accettazione
- [x] 2.6 Consuntivo, fattura a consuntivo e cruscotto al listino della commessa; test degli scenari di `consuntivo-commessa`

## 3. Frontend

- [x] 3.1 Servizio, pagine elenco e scheda dei listini con prezzi modificabili in riga, rotte e voce di menu; test Vitest e controllo che l'Operatore non veda la voce
- [x] 3.2 Componente di scelta del listino e campo nella scheda del soggetto; test Vitest del componente
- [x] 3.3 Preventivo (nuovo ed editor): proposta dal cliente, prezzi dal listino nella ricerca articoli, conferma di ricalcolo; test Vitest: confermato e rifiutato
- [x] 3.4 Commessa (nuova e scheda): listino proposto, in sola lettura quando non modificabile; test Vitest
- [x] 3.5 Editor fattura: scelta dell'articolo nelle righe, scelta del listino, conferma di ricalcolo; test Vitest
- [x] 3.6 Etichetta "Prezzo base" (scheda ed elenco articoli, distinta) e nota nella pagina di aggiornamento percentuale; verificare che test ed e2e esistenti passino

## 4. Verifica d'insieme

- [x] 4.1 e2e Playwright: listino, associazione al cliente, preventivo, commessa, saldo con gli stessi prezzi; fattura libera con cambio di listino
- [ ] 4.2 Eseguire `dotnet test`, i test Angular, il lint e `openspec validate price-lists --strict` senza errori
