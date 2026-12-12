# Tasks

## 1. Backend (solo test: nessuna modifica di logica né migration)

- [x] 1.1 In `AssenzeTests.cs` aggiungere i test delle assenze future: Ferie dal lunedì al venerdì del mese successivo (201, un'assenza per giorno lavorativo), Permesso di 2 h a +14 mesi (201), modifica ed eliminazione di un'assenza futura, lettura con `GET .../assenze?dal&al` futuri; verificare con `dotnet test --filter AssenzeTests` verde
- [x] 1.2 Aggiungere i test di isolamento e permessi su assenze future: Operatore su assenza futura di un collega → 404, Amministratore A con `dipendenteId` dell'azienda B → 400, utente non dipendente → 404; verificare con `dotnet test --filter AssenzeTests` verde
- [x] 1.3 Aggiungere un test dell'effetto sulla pianificazione: permesso di 3 h futuro → capienza 5 h in `GET .../admin/lavori-pianificati/occupazione`; ferie a giornata intera su un giorno con lavoro → `assenteGiornata` e occupazione oltre capienza; eliminazione → capienza ripristinata; simulazione della settimana con 5 h disponibili per quel giorno; verificare con `dotnet test` dei test di occupazione/simulazione verde
- [x] 1.4 Aggiungere un test che `GET .../periodi/{anno}/{mese}` di un mese futuro senza periodo risponda modificabile e che, con il mese futuro messo in verifica, un Operatore che crea un'assenza riceva 409; verificare con `dotnet test` verde
- [x] 1.5 In `InterventiTests.cs` aggiungere "intervento in un giorno con ferie future" → 400 "Non puoi registrare lavori futuri" e copia di ieri su domani → 400 senza interventi creati; verificare con `dotnet test --filter InterventiTests` verde

## 2. Frontend — scheda Oggi

- [x] 2.1 In `oggi.page.ts` abilitare sempre "giorno successivo" e far spostare `sposta(n)` di `n` giorni anche dai giorni futuri (niente salto a oggi), lasciando "Torna a oggi" nei giorni futuri; verificare con test Vitest in `oggi.page.spec.ts` (avanti di tre giorni da giovedì → domenica; indietro da lunedì prossimo → domenica)
- [x] 2.2 Nei giorni futuri mostrare il "+" (se `modificabile()`) che apre `ModaleAssenza` in creazione per la giornata mostrata; con ruolo `salvato` mostrare `messaggioAssenzeSalvate` e ricaricare restando sul giorno futuro; nei giorni passati/oggi il "+" resta su `/oggi/aggiungi`; verificare con test Vitest (giorno futuro: apertura del modale con `data` corretta e senza `dato`; mese in verifica: niente "+" e "Mese chiuso alle modifiche")
- [x] 2.3 Verificare/aggiornare che nei giorni futuri restino nascosti totale ore, avviso giornata vuota, "Registra" e le voci di copia del menu, e che la card di un'assenza futura si apra in modifica; aggiornare il commento della classe; verificare con test Vitest dedicati e `npm run lint`

## 3. Frontend — Storico

- [x] 3.1 In `storico.page.ts` rimuovere il blocco di "mese successivo" (`meseCorrente`) e rendere toccabili le celle future (apertura di `/oggi?data=…`), mantenendo lo stile attenuato e il colore delle assenze; verificare con test Vitest (navigazione a due mesi avanti con assenze colorate; tocco su un giorno futuro → navigazione alla scheda Oggi con quella data)

## 4. Verifica d'insieme

- [x] 4.1 Aggiungere a `frontend/e2e/assenze.spec.ts` lo scenario: dalla scheda Oggi avanti fino a lunedì prossimo, "+", Ferie giornata intera fino a venerdì, ritorno su lunedì con la card "Ferie"; poi Storico del mese con i giorni colorati; verificare con `npx playwright test assenze` verde
- [x] 4.2 Eseguire `dotnet test` del backend e `npm test` + `npm run lint` del frontend e verificare che siano tutti verdi

## Workflow follow-up

- Prima dell'apply creare e spostarsi sul branch `future-timesheets`.
- Archiviare il change dopo la revisione e il merge.
