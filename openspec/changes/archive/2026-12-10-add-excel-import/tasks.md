# Tasks

## 1. Backend – motore comune

- [x] 1.1 Creare il branch `add-excel-import` e la cartella `Rapportini.Api/Funzionalita/Importazioni/` con `ColonnaModello`, `ITracciato<TDati>`, DTO `AnteprimaDto<T>`/`ElementoAnteprima<T>`/`EsitoImportazioneDto` e `FileNonValidoException` (design D1–D2); verifica: `dotnet build` senza errori
- [x] 1.2 Implementare `ModelloExcel.Genera(tracciato)`: foglio dati, intestazioni, formati (valuta, testo per CAP/P.IVA), tendine su foglio "Elenchi" nascosto con `ErrorStyle = Warning`, foglio "Istruzioni" (D3); verifica: test xUnit `ModelloExcelTests` che riapre il file con ClosedXML e controlla fogli, intestazioni e liste di convalida
- [x] 1.3 Implementare `LettoreExcel.Leggi(stream, tracciato)`: colonne per intestazione normalizzata, colonne obbligatorie, limiti 1 MB/500 righe, righe vuote, numeri da cella o testo `1.234,50`, scelte case-insensitive, celle in errore, zeri iniziali di CAP/P.IVA (D4); verifica: `LettoreExcelTests` con file generati in memoria (colonne riordinate, intestazione mancante, 501 righe, `12,345`, CAP numerico 1234 → "01234")
- [x] 1.4 Implementare il calcolo degli stati (Errore / GiaPresente / Valido) con duplicati interni "Ripetuto alla riga N" e la conferma generica in transazione con rivalidazione e 400 `"riga N"` (D5, D7); verifica: test unitari sullo stato con un tracciato di prova
- [x] 1.5 Mappare gli endpoint `admin/importazioni/{anagrafica}/(modello|anteprima|conferma)` con metodo generico per tracciato, `DisableAntiforgery`, limite richiesta, `ConfermaValidator` (≤ 500 elementi) e registrazione in `Program.cs` (D2); verifica: test di integrazione che l'anagrafica sconosciuta dà 404, l'Operatore 403, il non membro 404, il file `.csv` 400

## 2. Backend – tracciati

- [x] 2.1 `TracciatoTipiAttivita`: colonne, chiave nome tra gli attivi, `TipoAttivitaValidator`, creazione con `Ordine` in coda; verifica: `ImportazioneTipiAttivitaTests` (anteprima senza effetti, Già presente con nome "decespugliatore " diverso solo per maiuscole/spazi, conferma, isolamento: nome presente solo in un'altra azienda → Valido e creato nell'azienda della rotta)
- [x] 2.2 `TracciatoAttrezzature`: Tipo costo a tendina, unità "h" per Orario, `AttrezzaturaValidator`, `Ordine` in coda; verifica: test con Unitario senza unità (Errore), Orario con unità ignorata, costo con 3 decimali (Errore), conferma di 12 righe
- [x] 2.3 `TracciatoMezzi`: targa normalizzata, chiave targa o nome tra gli attivi, `MezzoValidator`; verifica: test targa ripetuta nel file (Errore "Ripetuto alla riga N"), costo al km a 3 decimali accettato, mezzo creato nel frattempo → conferma 400 e nulla salvato
- [x] 2.4 Estrarre `CollegaAsync` di `Dipendenti.cs` in un metodo riusabile e implementare `TracciatoDipendenti` (ruolo e Registra ore con predefiniti, chiave email anche tra i disattivati, collegamento utente, `CacheAccessi.InvalidaAzienda`, unique violation → 400); verifica: test costo orario mancante, ruolo "Capo", email di dipendente disattivato (Già presente), dipendente collegato a utente esistente che poi accede all'azienda; i test esistenti di `Dipendenti` restano verdi
- [x] 2.5 `TracciatoClienti`: raggruppamento per nome normalizzato, dati dalla prima riga e conflitto "Dati del cliente diversi dalla riga N", indirizzo obbligatorio per riga, primo predefinito, chiave P.IVA/CF/nome anche tra i disattivati, `ClienteValidator`/`IndirizzoValidator`, creazione con `DaVerificare = false`, autore e `StatoDistanza = DaCalcolare` senza chiamare il servizio geografico (D6–D7); verifica: `ImportazioneClientiTests` (due righe → un cliente con due indirizzi e predefinito corretto, P.IVA errata, cliente riconosciuto per P.IVA con nome diverso, `FakeServizioGeografico` non invocato)
- [x] 2.6 Verificare riservatezza: nessun log dei valori delle celle nel codice di importazione e file elaborato solo in memoria; verifica: revisione del codice e test che il logger di prova non contiene i valori di una riga importata

## 3. Frontend

- [x] 3.1 Creare `core/importazioni.service.ts` (tipi `Anagrafica`, `AnteprimaImportazione<T>`, `scaricaModello` con blob e `scaricaFile`, `anteprima` multipart, `conferma`); verifica: `importazioni.service.spec.ts` (Vitest) con `HttpTestingController` su URL, FormData e corpo della conferma
- [x] 3.2 Creare `pagine/anagrafiche/importazione.page.ts` e la rotta `anagrafiche/importa/:anagrafica` con `soloAmministratore`: passi scarica/scegli/anteprima/esito, badge di stato, motivi, checkbox sui soli Validi, riepilogo, "Importa" disabilitato con errori, selezione vuota o richiesta in corso, avviso offline con `ConnessioneService` (D8); verifica: `importazione.page.spec.ts` (Vitest) sugli stati del pulsante, sulla deselezione e sull'avviso offline
- [x] 3.3 Per i clienti, dopo l'esito eseguire il ricalcolo delle distanze a blocchi con avanzamento e gestire 409 (link a Impostazioni) e 503; verifica: test Vitest con risposte simulate `rimanenti` 40 → 20 → 0, 409 e 503
- [x] 3.4 Aggiungere nella scheda Anagrafiche il pulsante "Importa da Excel" che apre l'importazione del segmento corrente; verifica: test Vitest/e2e che dal segmento Mezzi si arriva a `anagrafiche/importa/mezzi` e al ritorno la lista è ricaricata

## 4. Verifica d'insieme

- [x] 4.1 Test e2e Playwright `frontend/e2e/importazione.spec.ts`: scarico del modello mezzi, caricamento di un file con una riga in errore (Importa disabilitato), correzione e conferma, mezzi visibili nell'elenco; verifica: `npx playwright test importazione` verde
- [x] 4.2 Eseguire l'intera suite (`dotnet test`, `npm test`, lint) e `openspec validate add-excel-import --strict`; verifica: tutto verde
  - Eccezione approvata sul lint: `npm run lint` resta rosso per errori ESLint e file non formattati preesistenti (anteriori a questo change). I file nuovi dell'importazione sono puliti per ESLint e Prettier.

## Workflow follow-up

- Aprire la PR del branch `add-excel-import`, poi archiviare il change dopo il merge.
