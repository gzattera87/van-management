# Proposal

## Why

La pianificazione oggi mostra solo una settimana alla volta e non dice quanto è piena una giornata: per
distribuire i lavori l'Amministratore deve sommare a mente le durate previste di ogni dipendente e
confrontarle con le ore di lavoro, e non vede a colpo d'occhio i giorni liberi o sovraccarichi del mese.

## What Changes

- Nuova **vista mensile** nella schermata Pianificazione, alternativa alla vista settimanale tramite un
  selettore "Settimana | Mese": calendario da lunedì a domenica delle settimane del mese, con frecce
  mese precedente/successivo e "Oggi"; ogni giorno mostra il numero di lavori e l'occupazione; un tocco
  sul giorno apre la vista settimanale di quella settimana posizionata su quel giorno. La vista scelta
  resta memorizzata sul dispositivo.
- Nuovo **indicatore di occupazione** della giornata: ore pianificate / capienza, con barra e colore
  (libera, parziale, piena, oltre la capienza) e il testo delle ore, così da non dipendere solo dal colore.
  - Capienza di un dipendente in un giorno = le sue ore di lavoro giornaliere (nuovo campo del
    dipendente, default 8 h) meno le sue assenze del giorno (a giornata intera → 0).
  - Ore pianificate = somma delle durate previste dei lavori non annullati a cui è assegnato; un lavoro
    di squadra conta per ogni assegnato. Lavoro senza durate: se di giornata intera occupa tutta la
    capienza residua, se con ora vale 1 h; in entrambi i casi l'indicatore è marcato come "stima".
  - Occupazione della squadra in un giorno = somma su tutti i dipendenti che registrano le ore.
- Nuovo campo **ore di lavoro al giorno** nella scheda del dipendente (configurabile per dipendente,
  default 8, tra 0 e 24), per gestire anche i part-time. Le ore giornaliere dell'azienda restano solo il
  valore di un'assenza a giornata intera nel prospetto ore, invariato.
- Sabato e domenica senza lavori non mostrano l'indicatore; con lavori sì.
- Vista settimanale: indicatore per ogni cella dipendente × giorno della griglia e per ogni giorno
  (squadra) nell'intestazione di colonna; sul telefono nell'intestazione di ogni giorno con il dettaglio
  per dipendente.
- Vista mensile: indicatore della squadra in ogni giorno; con il filtro dipendente diventa quello del
  singolo dipendente. Il filtro cliente filtra i lavori ma non cambia l'occupazione (che riguarda le persone).
- Nuovo endpoint amministrativo `GET .../admin/lavori-pianificati/occupazione?dal&al&dipendenteId` che
  calcola lato backend minuti pianificati e capienza per giorno e dipendente (max 62 giorni come l'elenco).
- Database: nuova colonna `Dipendenti.OreGiornata` (migration con valore 8 per i dipendenti esistenti).

## Capabilities

### New Capabilities
<!-- nessuna -->

### Modified Capabilities
- `pianificazione-lavori`: il requisito "Vista di pianificazione" si estende con la vista mensile; nuovo
  requisito "Occupazione della giornata" (regole di calcolo, capienza, soglie e indicatore).
- `dipendenti`: il requisito "Gestione dei dipendenti" aggiunge le ore di lavoro al giorno.

## Impact

- Backend: `Rapportini.Api/Funzionalita/LavoriPianificati.cs` (nuovo endpoint e calcolo
  dell'occupazione), `Rapportini.Domain/Entita/Dipendente.cs` e `Funzionalita/Dipendenti.cs` (nuovo
  campo, DTO e validatore), mapping nel DbContext e migration EF Core `OreGiornataDipendenti`; test in
  `PianificazioneTests.cs` e nei test dei dipendenti.
- Frontend: `pagine/pianificazione/pianificazione.page.ts` (selettore di vista, vista mensile,
  indicatori), modale del dipendente in `pagine/anagrafiche/modali.ts`, `core/pianificazione.service.ts` (chiamata all'occupazione e funzioni pure per la griglia
  mensile e le soglie), `core/modelli.ts`; nuovo componente indicatore riusabile; test Vitest.
- API: solo aggiunte, retrocompatibili (`oreGiornata` facoltativo nella richiesta del dipendente, default 8); nessun impatto su agenda dei dipendenti, feed iCalendar, importi.
