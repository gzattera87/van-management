# Tasks

Prima di iniziare: creare il branch `modify-home` e spostarcisi.

## 1. Frontend

- [x] 1.1 Creare `pagine/gestione/gestione.page.ts` con le quattro voci Storico, Mese, Dashboard e Anagrafiche (elenco di segmenti, etichette e icone condiviso con la shell) e il suo test unitario; verificare con `npm run test:unit` che mostri le voci nell'ordine previsto e i relativi link
- [x] 1.2 Aggiungere in `app.routes.ts` la rotta `gestione` con `soloAmministratore`; verificare con `npm run test:unit` e a mano che un Amministratore apra `/gestione`
- [x] 1.3 In `shell.page.ts` ridurre le schede dell'Amministratore a `oggi` (se registra ore), `pianificazione`, `gestione`, `impostazioni`, in quest'ordine, e aggiornare `shell.page.spec.ts` (con e senza RegistraOre, passaggio a un'azienda da Operatore); verificare che i test passino
- [x] 1.4 In `shell.page.ts` selezionare `gestione` su `ionTabsDidChange` per i segmenti dell'area, solo per l'Amministratore, con test unitario per Amministratore e Operatore (`storico`); verificare che i test passino

## 2. Test

- [x] 2.1 Aggiornare `e2e/schede-per-ruolo.spec.ts`: elenco delle schede, apertura di ogni voce da "Gestione", scheda selezionata navigando e da URL diretto (`/mese`, `/mese/interventi`), "Pianificazione" selezionata sulla propria scheda, ritorno all'elenco, Operatore respinto da `/gestione` e con "Storico" selezionata; verificare con `npm run e2e -- schede-per-ruolo`
- [x] 2.2 Aggiungere un e2e che, a 360 px e 412 px di larghezza, controlla che ogni pulsante della barra sia interamente nella finestra e nessuna etichetta sia troncata (riducendo la spaziatura dei pulsanti se serve), e in `e2e/dashboard.spec.ts` verificare che l'Operatore non abbia `scheda-gestione`; verificare con `npm run e2e -- schede-per-ruolo dashboard`
- [x] 2.3 Eseguire l'intera suite con `npm test` in `frontend/` e verificare che passi
- [x] 2.4 Controllare su un telefono (Pixel 10a) o in emulazione che barra e pagina "Gestione" siano leggibili e toccabili

## Workflow follow-up

- Archiviare `add-planner` prima di archiviare `modify-home` (modificano lo stesso requisito di `ruoli-permessi`).
