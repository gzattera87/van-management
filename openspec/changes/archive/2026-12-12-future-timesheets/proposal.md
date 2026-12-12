# Proposal

## Why

Ferie e permessi si decidono in anticipo, ma l'app oggi non lascia andare oltre "oggi": la scheda Oggi blocca il
pulsante "giorno successivo" e nasconde il "+" nei giorni futuri, lo Storico non apre i giorni né i mesi futuri.
Il dipendente può segnare un'assenza solo il giorno stesso (o, con "Fino al", partendo da oggi), così la
pianificazione non vede in tempo chi sarà assente e l'Amministratore assegna lavori a persone in ferie.

Il backend accetta già assenze con data futura e la pianificazione (occupazione e simulazione) le conta già nella
capienza: manca la possibilità di registrarle dall'app e un requisito che fissi questo comportamento.

## What Changes

- La scheda Oggi permette di spostarsi liberamente nei giorni futuri, un giorno alla volta, senza limite.
- In un giorno futuro il "+" apre direttamente il modulo di nuova assenza (niente scheda "Attività"): nel futuro
  si registrano solo assenze. Le assenze future si vedono, si modificano e si eliminano come quelle passate.
- Lo Storico permette di aprire i mesi futuri e di toccare i giorni futuri per aprirli nella scheda Oggi; le
  assenze future sono colorate come le altre.
- Gli interventi restano vietati nel futuro: il backend continua a rispondere 400 "Non puoi registrare lavori
  futuri" e la copia di una giornata non accetta destinazioni future.
- Requisito esplicito: un'assenza può avere qualunque data futura (nessun limite oltre alle regole del mese) e,
  una volta registrata, riduce la capienza del dipendente nella pianificazione e nella simulazione.

## Capabilities

### New Capabilities

_Nessuna._

### Modified Capabilities

- `assenze`: nuovo requisito sulle assenze future (date senza limite, effetto sulla capienza della pianificazione).
- `inserimento-rapido`: l'aggiunta dalla scheda Oggi in un giorno futuro apre solo il modulo di assenza; la scheda
  Oggi si sposta anche nei giorni futuri.
- `interventi`: la consultazione nello Storico include mesi e giorni futuri (per le assenze); resta il divieto di
  interventi futuri.

## Impact

- Frontend: `pagine/oggi/oggi.page.ts` (navigazione, "+" e menu nei giorni futuri), `pagine/storico/storico.page.ts`
  (mese successivo e celle future), test Vitest relativi; eventuale e2e Playwright delle ferie future.
- Backend: nessuna modifica di logica attesa; nuovi test xUnit su assenze future e sul loro effetto
  sull'occupazione e sulla simulazione.
- Nessuna migration, nessuna nuova API.
