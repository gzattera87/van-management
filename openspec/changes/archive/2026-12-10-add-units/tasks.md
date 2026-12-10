# Tasks

## 1. Backend – modello dati e migration

- [x] 1.1 Verificare che `add-excel-import` sia mergiato e archiviato (`openspec/specs/import-excel/spec.md` presente), poi creare il branch `add-units` da `main` aggiornato; verifica: `git branch --show-current` = `add-units` e `openspec validate add-units` senza errori sulla spec `import-excel`
- [x] 1.2 Aggiungere l'entità `UnitaMisura` (costante `SiglaOre = "h"`), `Attrezzatura.UnitaMisuraId` + navigazione al posto della stringa, `TipoAnagrafica.UnitaMisura` e la configurazione in `RapportiniDbContext` (alternate key, FK composita Restrict, check `CK_UnitaMisura_Sistema`, rimozione `CK_Attrezzature_UnitaOraria`) secondo design D1; verifica: `dotnet build` compila (gli errori di compilazione nei punti d'uso guidano i task 2.x)
- [x] 1.3 Generare la migration `UnitaMisura` e completarla con lo SQL di D5 (indici unici parziali su `lower("Sigla")` e su `Sistema`, unità "h", unità dai dati con unificazione delle varianti, unità iniziali mancanti, collegamento delle attrezzature, NOT NULL, drop della colonna di testo) e il `Down` che ricrea la colonna dalle sigle; verifica: test xUnit `MigrazioneUnitaMisuraTests` (Testcontainers) che migra fino a `Promemoria`, inserisce attrezzature "sacco", "Sacco ", "viaggio", Orarie "h" e una Unitaria "h", applica `UnitaMisura` e controlla unità create, collegamenti e unità iniziali senza duplicati; `Down` riporta le sigle in `Attrezzature.UnitaMisura`
- [x] 1.4 Estendere `VerificaUtilizzoInterventi` con `TipoAnagrafica.UnitaMisura` (attrezzature attive e non); verifica: coperto dal test 2.1 "Unità usata"

## 2. Backend – endpoint e letture

- [x] 2.1 Implementare `MapUnitaMisura` in `Funzionalita/Anagrafiche.cs` (DTO, request, `UnitaMisuraValidator`, GET/POST/PUT/DELETE/ordine, protezione dell'unità `Sistema`, 409 sigla duplicata tra le attive) e registrarlo in `Program.cs` (design D2); verifica: `UnitaMisuraTests` con gli scenari della spec `unita-misura` (nuova unità in coda, "PZ " duplicata → 409, sigla di 16 caratteri → 400, riordino, stessa sigla in un'altra azienda, Id di altra azienda → 404, non membro → 404, Operatore → 403, unità usata → 200 `disattivato`, mai usata → 204, "h" modificata/disattivata/eliminata → 400)
- [x] 2.2 Aggiornare attrezzature: `AttrezzaturaRequest.UnitaMisuraId`, `AttrezzaturaDto` con `unitaMisuraId` e `unitaMisura` (sigla), validatore e `SalvaAttrezzaturaAsync` (Orario → unità di sistema; Unitario: unità di altra azienda/inesistente → 400, "h" → 400, disattivata → 400 salvo se è già quella dell'attrezzatura) secondo D3; verifica: `AnagraficheTests` aggiornati (`unitaMisura` → `unitaMisuraId`) più i nuovi scenari della spec `attrezzature` (unità di altra azienda, disattivata, "h" per Unitario, unità disattivata già in uso mantenuta)
- [x] 2.3 Proiettare la sigla da `UnitaMisura.Sigla` in `CatalogoAttrezzatura`, `UtilizzoDto`/`UtilizzoAdminDto` e `ReportClienti.cs`; verifica: test esistenti di cataloghi (forma JSON `id, nome, tipoCosto, unitaMisura`), `InterventiTests`, `InserimentoRapidoTests` e report verdi dopo l'adeguamento dei dati di prova; nuovo test "Sigla rinominata" (rinomina "sacco" → l'intervento e il report mostrano la nuova sigla, importi invariati)
- [x] 2.4 Aggiornare `DatiInizialiAzienda` con le unità iniziali (D4) e le attrezzature di esempio collegate per sigla; verifica: test "Primo avvio" su azienda nuova (unità h di sistema, pz, sacco, viaggio, m³, kg, l, m in ordine; Conferimento verde → viaggio, Terriccio → sacco, Orarie → h) e test esistente sulle attrezzature iniziali verde

## 3. Backend – import Excel

- [x] 3.1 Estendere il motore: `ColonnaModello.Suggerimenti` (tendina in "Elenchi" con `ErrorStyle = Warning`, nessun controllo stretto in `LettoreExcel`), `IModello.PreparaAsync` con default vuoto, endpoint `modello` async con DbContext e tracciati creati per richiesta tramite factory (D6); verifica: `ModelloExcelTests` controlla la convalida a elenco della colonna con suggerimenti; test esistenti dell'import verdi
- [x] 3.2 Aggiornare `TracciatoAttrezzature`: `PreparaAsync` carica le unità attive non di sistema, tendina delle sigle, risoluzione senza distinzione di maiuscole/spazi, errore "Unità di misura sconosciuta: {valore}", `DatiAttrezzatura.UnitaMisuraId`, istruzioni aggiornate; verifica: `ImportazioneAnagraficheTests` con gli scenari della spec `import-excel` (tendina con pz e sacco senza h, " SACCO" → Valida e collegata a "sacco", "bancale" → Errore e nessuna unità creata, "bancale" solo nell'azienda B → Errore, unità disattivata tra anteprima e conferma → 400 e nulla salvato)
- [x] 3.3 Aggiungere `TracciatoUnitaMisura` (Sigla*, Descrizione; chiave sigla tra le attive; Ordine in coda) e registrarlo; verifica: test modello `modello-unita-misura.xlsx` con colonne Sigla, Descrizione e foglio Istruzioni, "Sacco" con "sacco" esistente → Già presente, conferma crea le unità nuove; Operatore → 403

## 4. Frontend

- [x] 4.1 Aggiornare `core/modelli.ts` (`UnitaMisura`, `UnitaMisuraInput`, `Attrezzatura.unitaMisuraId`, `AttrezzaturaInput` con `unitaMisuraId`) e `core/anagrafiche.service.ts` (`unitaMisura()`, `salvaUnitaMisura()`, `elimina`/`riordina` con `'unita-misura'`); verifica: `npm run build` senza errori e test Vitest del servizio su URL e corpo delle richieste
- [x] 4.2 Aggiungere `ModaleUnitaMisura` in `modali.ts` (sigla max 15, descrizione, attiva, elimina con avviso di disattivazione, avviso che la sigla cambia anche nei rapportini registrati) e il segmento "Unità" in `anagrafiche.page.ts` (elenco riordinabile, badge "sistema" non apribile, importazione verso `unita-misura`); verifica: `anagrafiche.page.spec.ts` (Vitest) sul segmento, sulla riga di sistema non apribile e sulla navigazione a `anagrafiche/importa/unita-misura`
- [x] 4.3 Sostituire in `ModaleAttrezzatura` il campo di testo con `ion-select` sulle unità attive non di sistema (più l'unità attuale se disattivata), passate da `AnagrafichePage` via `componentProps`, e inviare `unitaMisuraId`; verifica: test Vitest del modale (opzioni senza "h", unità disattivata attuale presente, `valido()` falso senza unità per "A unità", payload con `unitaMisuraId`)
- [x] 4.4 Aggiungere `'unita-misura'` a `Anagrafica`/`ANAGRAFICHE` di `importazioni.service.ts`; verifica: `importazioni.service.spec.ts` e `importazione.page.spec.ts` verdi con il caso `unita-misura`

## 5. Verifica d'insieme

- [x] 5.1 Aggiornare gli e2e Playwright (`anagrafiche.spec.ts`: mock con `unitaMisuraId`, creazione di un'unità e di un'attrezzatura Unitaria che la sceglie; mock di `interventi`, `inserimento-rapido`, `offline` invariati nel formato); verifica: `npx playwright test` verde
- [x] 5.2 Eseguire l'intera suite (`dotnet test`, `npm test`, lint) e `openspec validate add-units --strict`; verifica: tutto verde
  - Eccezione approvata sul lint: `npm run lint` resta rosso per errori ESLint e file non formattati preesistenti (anteriori a questo change). Nei file modificati le segnalazioni ESLint non aumentano; i file di test nuovi sono puliti per ESLint e Prettier.

## Workflow follow-up

- Aprire la PR del branch `add-units`, poi archiviare il change dopo il merge.
