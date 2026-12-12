# Proposal

## Why

Quando un dipendente dimentica di compilare il rapportino o sbaglia un'ora, l'Amministratore oggi può correggere
solo dalla scheda "Mese" (Gestione), che lavora per mese e non per giornata, e non ha un modo comodo per
inserire un intervento o un'assenza a nome di un collega. La scheda "Oggi" è il punto in cui si compila la
giornata: l'Amministratore deve poterla usare anche per le altre persone, scegliendo su chi opera.

Il backend ha già gli endpoint amministrativi per creare, modificare ed eliminare interventi e assenze di
qualunque dipendente (`admin/interventi`, `admin/assenze`): manca la loro esposizione nella scheda Oggi e
nel modulo di aggiunta.

## What Changes

- Nella scheda "Oggi", solo per l'Amministratore, compare un filtro "Persona" con i dipendenti attivi che
  registrano ore, preimpostato su se stesso. Scegliendo un'altra persona la scheda mostra la giornata di
  quella persona: interventi, assenze, lavori pianificati (e "Prossimi lavori" su oggi), totale ore e avvisi.
- Con un'altra persona selezionata l'Amministratore può aprire, modificare ed eliminare i suoi interventi e
  le sue assenze, e registrare un suo lavoro pianificato con "Registra", con le stesse regole di oggi (mese
  non chiuso, niente interventi futuri, limite di 16 ore della persona).
- La scelta resta nell'URL (`?dipendente=<id>`), così tornando dal modulo o cambiando giorno la persona resta.
- Il modulo di aggiunta ("+": schede "Attività" e "Ferie o permessi", e modale di assenza nei giorni futuri)
  mostra all'Amministratore un campo "Persona" preimpostato sulla persona del filtro (quindi su se stesso se
  il filtro non è cambiato). Solo l'Amministratore vede e può cambiare questo campo; per l'Operatore il
  modulo resta identico e il server continua a ignorare `dipendenteId`.
- In modifica di un intervento o di un'assenza la persona si mostra ma non si cambia.
- Con un'altra persona selezionata non si mostrano le proposte dei colleghi né la coda offline (sono dati del
  dispositivo e dell'utente), non si offrono le azioni di copia della giornata e il modulo non propone i
  "colleghi presenti"; il salvataggio per un'altra persona richiede la rete.
- Nuovi endpoint amministrativi di sola lettura per la giornata di un dipendente: interventi della giornata
  e agenda dei lavori pianificati.

## Capabilities

### New Capabilities

_Nessuna._

### Modified Capabilities

- `interventi`: nuovo requisito sulla scheda Oggi dell'Amministratore per un altro dipendente (filtro
  "Persona", consultazione e modifica); il requisito "Inserimento per conto di un dipendente" si estende
  alla scheda Oggi.
- `inserimento-rapido`: nuovo requisito sulla scelta della persona nel modulo di aggiunta (solo
  Amministratore, preimpostata sulla persona del filtro).

## Impact

- Backend (`Funzionalita/Interventi.cs`, `Funzionalita/CalendarioDipendente.cs`, `Program.cs`): nuovi
  `GET admin/interventi/giornata` e `GET admin/agenda`; nessuna modifica agli endpoint esistenti; test xUnit.
- Frontend: `pagine/oggi/oggi.page.ts` (filtro e caricamento per persona), `pagine/intervento/intervento.page.ts`
  e `pagine/oggi/modulo-assenza.ts` / `modale-assenza.ts` (campo "Persona", salvataggio con le API admin),
  `core/interventi.service.ts`, `core/agenda.service.ts`, `core/assenze.service.ts`; test Vitest ed e2e Playwright.
- Nessuna migration, nessun cambiamento per l'Operatore. L'Amministratore con RegistraOre = false resta
  senza scheda Oggi e continua a usare Gestione → Mese.
