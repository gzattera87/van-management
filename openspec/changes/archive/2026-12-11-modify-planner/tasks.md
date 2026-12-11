# Tasks

## 0. Preparazione

- [x] 0.1 Creare e spostarsi sul branch `modify-planner`; verifica: `git branch --show-current` restituisce `modify-planner`

## 1. Backend — Ore di lavoro al giorno del dipendente

- [x] 1.1 Proprietà `Dipendente.OreGiornata` (default 8) e mapping `numeric(4,2)` con check `CK_Dipendenti_OreGiornata` nel DbContext (design D0); verifica: la soluzione compila
- [x] 1.2 Migration EF Core `OreGiornataDipendenti` (colonna NOT NULL DEFAULT 8 e check); verifica: test Testcontainers che applica le migration e controlla che un dipendente inserito prima abbia 8 e che 0 e 25 violino il check
- [x] 1.3 `DipendenteRequest` con `OreGiornata = 8m` in coda, `DipendenteDto` con `OreGiornata`, regola del validatore (> 0, <= 24); verifica: test API su creazione senza il campo (salvato 8), part-time a 4, 400 su 0 e 25 con errore su `oreGiornata`, agenda dell'Operatore senza `oreGiornata` nel JSON

## 2. Backend — Calcolo dell'occupazione

- [x] 2.1 `CalcoloOccupazione` puro in `Rapportini.Domain` con le regole del design D2 (capienza dalle ore del dipendente meno assenze, giornata intera di assenza → 0, minimo 0; lavori annullati esclusi; con ora senza durata = 60 min; giornata intera senza durata = capienza residua, una sola volta; capienza 0 → vale la giornata piena; flag `Stima`); verifica: unit test xUnit per ogni scenario di "Calcolo dell'occupazione della giornata" (parziale, squadra, part-time a 4 h, assenza a ore, ferie con lavoro, giornata intera senza durate, con ora senza durate, due lavori di giornata intera senza durata)
- [x] 2.2 DTO `OccupazioneDto`, `GiornoOccupazioneDto`, `OccupazioneDipendenteDto` ed endpoint `GET /admin/lavori-pianificati/occupazione?dal&al&dipendenteId` in `LavoriPianificati.cs` (default settimana corrente, 400 su `al < dal` e oltre 62 giorni, un elemento per ogni data, dipendenti attivi con RegistraOre più gli assegnati nell'intervallo); verifica: test Testcontainers in `PianificazioneTests.cs` su totali di giorno e dipendente, lavoro annullato escluso, ore di Luca cambiate a 6 (solo Luca cambia), `OreGiornata` dell'azienda cambiata senza effetto, squadra con un dipendente in ferie (24 h)
- [x] 2.3 Test di isolamento e permessi dell'occupazione: Operatore → 403, utente non dipendente → 404, `dipendenteId` di un'altra azienda → nessun dato dell'altra azienda, JSON senza campi di prezzo, intervallo di 90 giorni → 400; verifica: `dotnet test` verde

## 3. Frontend — Ore di lavoro nella scheda del dipendente

- [x] 3.1 Campo `oreGiornata` nel modello `Dipendente` di `core/modelli.ts` e `ion-input` "Ore di lavoro al giorno" nella modale del dipendente (`pagine/anagrafiche/modali.ts`), visibile solo con RegistraOre, default 8, step 0,5; verifica: test Vitest della modale (valore predefinito 8, campo nascosto senza RegistraOre, valore inviato nella richiesta)

## 4. Frontend — Servizio e indicatore

- [x] 4.1 Modelli `Occupazione*` in `core/modelli.ts` e `PianificazioneService.occupazione(dal, al, dipendenteId?)`; verifica: test Vitest con `HttpTestingController` su URL e parametri
- [x] 4.2 Funzioni pure in `core/pianificazione.service.ts`: `livelloOccupazione` (soglie D3: libera, parziale < 90%, piena 90–100%, oltre > 100% o capienza 0 con minuti) e `giorniMese(primo)` (da lunedì a domenica, 35 o 42 giorni); verifica: test Vitest sui confini 0, 89%, 90%, 100%, 101%, capienza 0 e su mesi che iniziano di lunedì e di domenica
- [x] 4.3 Componente `indicatore-occupazione.component.ts` (barra, testo "5/8 h" con mezz'ore "7,5", asterisco e `aria-label`/`title` di stima, variante compatta, classe del livello); verifica: test Vitest sul testo, sul livello "Oltre" con "10/8 h" e sulla stima

## 5. Frontend — Vista settimanale con occupazione

- [x] 5.1 Caricare in parallelo elenco e occupazione nella pagina (protezione `ultima`, errore dell'occupazione che non svuota i lavori); verifica: test Vitest della pagina con occupazione in errore → lavori visibili, nessun indicatore
- [x] 5.2 Griglia: indicatore per cella dipendente × giorno e per giorno nell'intestazione (squadra o dipendente filtrato), nessun indicatore su sabato/domenica senza lavori; verifica: test Vitest sulla griglia con i dati dello scenario "Griglia settimanale"
- [x] 5.3 Elenco telefono: indicatore della squadra nell'intestazione del giorno e chip compatti per i dipendenti con minuti o assenze; verifica: test Vitest dello scenario "Elenco sul telefono"

## 6. Frontend — Vista mensile

- [x] 6.1 Selettore `ion-segment` "Settimana | Mese" con preferenza in `localStorage` (`pianificazione.vista`), signal `meseCorrente`, frecce ±1 mese, "Oggi" e titolo `etichettaMese`; passaggi tra le viste come in D5; verifica: test Vitest su navigazione e vista ricordata
- [x] 6.2 Griglia del mese: riquadri con numero del giorno (fuori mese attenuato, oggi evidenziato), numero di lavori non annullati filtrati e indicatore compatto della squadra o del dipendente filtrato; caricamento di elenco e occupazione sull'intervallo di `giorniMese`; verifica: test Vitest sugli scenari "Filtro cliente nel mese" e "Mese con filtro dipendente"
- [x] 6.3 Tocco su un giorno → vista settimanale della settimana del giorno con scroll all'intestazione sul telefono; verifica: test Vitest dello scenario "Dal mese al giorno"

## 7. Verifica d'insieme

- [x] 7.1 Estendere `frontend/e2e/pianificazione.spec.ts`: passaggio a "Mese", indicatore di un giorno con lavoro pianificato, tocco sul giorno che riapre la settimana; verifica: Playwright verde
- [x] 7.2 Build e test completi (`dotnet test`, `npm test`, `npm run build`, lint) senza errori; verifica: comandi verdi
- [x] 7.3 Controllo manuale su schermo largo e su telefono (vista settimana e mese, livelli dei colori, stima) con dati di prova; verifica: screenshot o nota nel PR

## Workflow follow-up

- Archiviare il change dopo il merge del PR.
