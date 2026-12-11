# Tasks

## 0. Preparazione

- [x] 0.1 Creare e spostarsi sul branch `register-activity`; verifica: `git branch --show-current` restituisce `register-activity`

## 1. Backend — Dati e migration

- [x] 1.1 Enum `ModalitaChiusuraLavori` (`Totale = 1`, `Parziale = 2`), proprietà `Azienda.ModalitaChiusuraLavori` (default Totale) e `LavoroDaFare.Riaperta`; mapping nel DbContext con `HasConversion<short>()`, default in database e check `CK_Aziende_ModalitaChiusuraLavori` e `CK_LavoriDaFare_ChiusoRiaperta` (design D1); verifica: la soluzione compila
- [x] 1.2 Migration EF Core `AddChiusuraLavoriDaInterventi`; verifica: test Testcontainers `MigrazioneChiusuraLavoriTests` che applica le migration e controlla che un'azienda esistente abbia modalità 1, una voce esistente `Riaperta = false`, e che modalità 3 e `Chiuso AND Riaperta` violino i check

## 2. Backend — Impostazioni

- [x] 2.1 `ImpostazioniDto` con `ModalitaChiusuraLavori?` in coda (null = invariata), validazione `IsInEnum`, lettura e salvataggio in `Impostazioni.cs` (design D4); verifica: test API su valore predefinito Totale, passaggio a Parziale, PUT senza il campo che lascia la modalità invariata, valore non ammesso → 400, modalità indipendente tra azienda A e B, Operatore → 403, utente non dipendente → 404, `GET /cataloghi` senza la modalità

## 3. Backend — Avanzamento e chiusura delle voci

- [x] 3.1 `AvanzamentoLavori.CalcolaAsync` per assegnazione con minuti registrati (`Intervento.MinutiTotali` delle assegnazioni con intervento, anche su lavori annullati) e minuti pianificati solo delle assegnazioni non svolte; `AvanzamentoVoce` con `MinutiRegistrati`, residui/oltre/stato secondo le formule di design D2 e valore `StatoLavoroDaFare.Parziale` in coda; verifica: unit test xUnit di `AvanzamentoVoce` su tutte le combinazioni di D2 (Totale con 1 h su 20 h → Chiuso, Parziale 6/20 → Parziale, 20/20 e 24/20 → Chiuso con 4 h oltre, riaperta in Totale con 6 h → InParte 14 h, chiusa a mano → Chiuso)
- [x] 3.2 Espressione condivisa `Chiusa(...)` traducibile da EF Core (design D3) e filtro `stato=parziali` nel `GET` della lista; `LavoroDaFareDto` con `MinutiRegistrati`, `ChiusuraAutomatica`, `Riaperta` in coda; verifica: test Testcontainers sugli scenari di "Ore registrate di una voce" (lavoro collegato, squadra 4 h + 3 h, intervento non collegato, eliminato, spostato di dipendente o cliente, durata corretta, interventi di un'altra azienda) e sui filtri Aperte/Parziali/Chiuse con voci chiuse a mano e dalle ore
- [x] 3.3 Endpoint `chiudi` (azzera `Riaperta`) e `riapri` (imposta `Riaperta` solo se la voce è chiusa dalle ore registrate) secondo design D4; verifica: test API su chiusura a mano di una voce Parziale, riapertura di una voce chiusa dalle ore che resta aperta dopo un altro intervento collegato, richiusura e nuova riapertura, riapertura di una voce chiusa a mano senza ore (`Riaperta` resta false), stima aumentata in Parziale che riporta la voce Parziale, Operatore → 403 su chiudi/riapri, id di un'altra azienda → 404
- [x] 3.4 Cambio di modalità retroattivo; verifica: test API "Da Parziale a Totale" (voce 6/20 diventa Chiusa), "Da Totale a Parziale" (diventa Parziale con 14 h residue), voce chiusa a mano che resta Chiusa, risposta della lista senza campi di prezzo

## 4. Backend — Collegamento dei lavori e simulazione

- [x] 4.1 `LavoriPianificati.cs` usa la condizione condivisa per "La voce è chiusa" (creazione, modifica che aggiunge il collegamento, duplica); verifica: test API su nuovo lavoro collegato a una voce chiusa dalle ore → 400, modifica di un lavoro già collegato a una voce chiusa dalle ore consentita, lavoro non svolto di una voce chiusa dalle ore che si registra ancora
- [x] 4.2 `SimulazionePianificazione.cs` usa la condizione condivisa nel caricamento delle voci e nella rivalidazione della conferma, e `AvanzamentoVoce.Residui` aggiornato; verifica: test Testcontainers su voce chiusa dalle ore esclusa, voce Parziale 6/20 con al massimo 14 h proposte, conferma dopo una registrazione che chiude la voce in Totale → 409 senza lavori creati; `dotnet test` verde

## 5. Frontend — Impostazioni

- [x] 5.1 `core/modelli.ts` (`Impostazioni.modalitaChiusuraLavori`) e sezione "Lista lavori" in `impostazioni.page.ts` con la scelta Totale/Parziale e le spiegazioni di design D5; verifica: test Vitest in `impostazioni.page.spec.ts` che la scelta viene caricata e inviata nel PUT

## 6. Frontend — Lista lavori

- [x] 6.1 `LavoroDaFare` con `minutiRegistrati`, `chiusuraAutomatica`, `riaperta` e stato `'Parziale'`; filtro "Parziali" nel servizio e nel componente; verifica: test Vitest del servizio sull'URL con `stato=parziali`
- [x] 6.2 `lista-lavori.component.ts`: badge Parziale, "Chiusa · ore registrate", avanzamento "registrate + pianificate / stima" con barra a due segmenti; verifica: test Vitest del componente su voce Parziale, voce chiusa dalle ore e voce con ore oltre la stima
- [x] 6.3 `lavoro-da-fare.modal.ts`: Chiudi per le voci Parziali, Riapri per le voci chiuse dalle ore con il testo "Resterà aperta finché non la chiudi tu"; verifica: test Vitest in `lavoro-da-fare.modal.spec.ts` sulle chiamate chiudi/riapri e sui testi

## 7. Verifica d'insieme

- [x] 7.1 E2E Playwright `frontend/e2e/lista-lavori-chiusura.spec.ts`: l'Amministratore crea una voce da 4 h e un lavoro collegato per Luca; Luca registra 1 h da "Registra" e la voce risulta "Chiusa · ore registrate"; l'Amministratore passa a Parziale e la voce risulta Parziale con 3 h residue, poi la chiude a mano; verifica: `npx playwright test lista-lavori-chiusura` verde
- [x] 7.2 Suite complete: `dotnet test`, `npx vitest run`, `npx ng build` e `openspec validate register-activity --strict`; verifica: tutti verdi

## Workflow follow-up

- Archiviare il change dopo la revisione (`openspec archive register-activity`) e verificare le spec risultanti in `openspec/specs/lista-lavori`, `openspec/specs/impostazioni-azienda` e `openspec/specs/simulazione-pianificazione`.
