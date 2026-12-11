# Tasks

## 1. Branch

- [x] 1.1 Creare e spostarsi sul branch `modify-add` e verificare con `git branch --show-current`

## 2. Modulo dell'assenza riusabile

- [x] 2.1 Estrarre da `pagine/oggi/modale-assenza.ts` il componente `ModuloAssenza` (`pagine/oggi/modulo-assenza.ts`) con input `data`, `dato`, `passo`, metodi `salva()`/`elimina()`, signal `inCorso` e output `esito` (`salvato`/`eliminato` con il dato); verificare con un test Vitest che `salva()` chiami `AssenzeService.crea` con la stessa `AssenzaInput` di oggi ed emetta `esito`
- [x] 2.2 Ridurre `ModaleAssenza` a header "Annulla"/"Salva" + `<app-modulo-assenza>` che chiude la modale sull'esito; verificare che `e2e/assenze.spec.ts` sulla modifica/eliminazione di un'assenza esistente passi senza modifiche
- [x] 2.3 Spostare il testo della conferma (es. "3 giorni di ferie registrati", "… registrata") da `OggiPage.moduloAssenza` in una funzione condivisa di `core/assenze.service.ts` e verificarla con un test Vitest sui casi uno/più giorni

## 3. Schermata di aggiunta con le schede

- [x] 3.1 Aggiungere in `app.routes.ts` la rotta `oggi/aggiungi` verso la pagina Intervento con `data: { schede: true }` e leggere il flag in `ionViewWillEnter` (signal `schede`); verificare con un test Vitest che su `/oggi/nuovo` le schede non compaiano
- [x] 3.2 Mostrare nell'header, solo con `schede()` e `nuovo()`, un `ion-segment` "Attività" (predefinita, `scheda-attivita`) / "Ferie o permessi" (`scheda-assenza`) e un titolo che segue la scheda; verificare con un test Vitest della pagina Intervento
- [x] 3.3 Sulla scheda "Ferie o permessi" mostrare `<app-modulo-assenza>` per il giorno ricevuto in query e un footer "Salva" (`salva-assenza`) al posto di contenuto e footer dell'intervento; sull'esito mostrare il toast condiviso e tornare a `/oggi?data=…`; verificare con un test Vitest che il cambio di scheda conservi il cliente scelto

## 4. "+" della scheda Oggi

- [x] 4.1 In `oggi.page.ts` sostituire `ion-fab-list` con un solo `ion-fab-button` (`nuovo`) che naviga a `/oggi/aggiungi?data=<giornata>`, togliere `nuovaAssenza()` e gli stili del ventaglio; verificare con un test in `oggi.page.spec.ts` la navigazione e che il "+" resti nascosto su un mese non modificabile

## 5. Test end-to-end

- [x] 5.1 Aggiornare gli e2e che toccano `nuovo` → `nuovo-intervento` (interventi, inserimento-rapido, offline, sblocco-biometrico) al solo tocco su `nuovo`, e `chiusura-mensile.spec.ts` a verificare l'assenza di `nuovo`; verificare con `npx playwright test` sui file toccati
- [x] 5.2 Aggiornare `e2e/assenze.spec.ts` (maltempo e assenza di più giorni) al percorso `nuovo` → `scheda-assenza` → `salva-assenza` e aggiungere uno scenario sul ritorno ad "Attività" senza perdita dei dati; verificare con `npx playwright test e2e/assenze.spec.ts`
- [x] 5.3 Eseguire `npm run lint`, `npx vitest run` e l'intera suite Playwright del frontend e verificare che passino (chiuso con `ng test` e Playwright passati; il lint fallisce per problemi preesistenti, rimandati a un change separato)

## Workflow follow-up

- Aprire la PR del branch `modify-add` e, dopo il merge, archiviare il change.
