# Tasks

## 1. Menu laterale comprimibile

- [x] 1.1 In `shell.page.ts` aggiungere il signal `menuCompresso` persistito in `localStorage`, il pulsante di compressione/riapertura (solo Gestione, da 992 px) e `[when]` dinamico; verifica: test Vitest del componente (stato iniziale, toggle, persistenza) e `npm test` verde
- [x] 1.2 Test e2e Playwright: a 1280 px comprimi, il contenuto occupa tutta la larghezza, ricarica e resta compresso; a 800 px e in Officina il pulsante non c'è; verifica: `npx playwright test` sul nuovo spec

## 2. Tasto «Indietro» nelle unità di misura

- [x] 2.1 Aggiungere `ion-back-button` (`/gestione/configurazione`) a `unita-misura.page.ts`; verifica: test e2e esistente delle unità esteso con il click su «Indietro» e apertura diretta dell'URL

## 3. Importazione categorie di articolo

- [x] 3.1 Estrarre da `TracciatoArticoli` l'helper condiviso per percorso e indice delle categorie; verifica: i test backend degli articoli passano invariati
- [x] 3.2 Nuovo `TracciatoCategorie` registrato in `ImportazioniEndpoints` (gruppo Gestione) con modello, istruzioni, avviso per superiori mancanti, ordine in coda; verifica: test xUnit (modello, già presente, superiore mancante, più di due livelli, conferma, 403 Operatore)
- [x] 3.3 Client: voce in `ANAGRAFICHE` e pulsante «Importa da Excel» in `categorie.page.ts`; verifica: test Vitest di `importazione.page` e e2e di importazione categorie

## 4. Importazione tipi di lavorazione

- [x] 4.1 Nuovo `TracciatoTipiLavorazione` (gruppo Amministratore) con `PreparaAsync` sulle aliquote; verifica: test xUnit (aliquota vuota → predefinita, codice sconosciuto, tariffa mancante, duplicato per nome, 403 Ufficio)
- [x] 4.2 Client: voce in `ANAGRAFICHE` con `soloAmministratore`, guardia `importazionePermessa` aggiornata, pulsante in `tipi-lavorazione.page.ts` solo all'Amministratore; verifica: `guards.spec.ts` esteso e e2e dei ruoli

## 5. Importazione aliquote IVA

- [x] 5.1 Nuovo `TracciatoAliquoteIva` (gruppo Amministratore), mai predefinite; verifica: test xUnit (0% senza natura, natura con % > 0, codice duplicato, importazione valida, 403 Ufficio)
- [x] 5.2 Client: voce in `ANAGRAFICHE` e pulsante in `aliquote-iva.page.ts` solo all'Amministratore; verifica: e2e di importazione aliquote

## 6. Specifiche e chiusura

- [x] 6.1 Eseguire l'intera suite (`dotnet test`, `npm test`, Playwright) e `openspec validate menu-collassabile-e-importazioni-config --strict`; verifica: tutto verde
