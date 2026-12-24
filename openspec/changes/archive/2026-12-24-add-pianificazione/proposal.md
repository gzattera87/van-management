## Why

Le fasi dicono cosa resta da fare, non chi e quando. Serve una vista della settimana che tenga conto di ferie, scadenze e spazio in
officina. green-sheets ha già griglia, trascinamento, occupazione, simulazione, calendario e notifiche: cambiano l'oggetto da
pianificare, che diventa la fase, e il criterio di vicinanza, che diventa la continuità sullo stesso veicolo.

## What Changes

- **Pianificazione** delle fasi per persona e giorno, con trascinamento e vista mensile.
- **Occupazione** di persone e **posti in officina**.
- **Scadenze e precedenze** sulle fasi: non prima del, entro il, dopo un'altra fase, persona preferita.
- **Proposta automatica** della settimana, da confermare.
- **Agenda** dell'Operatore e calendario personale.
- **Notifiche**: assegnazioni, spostamenti, ore non registrate, mese da chiudere.

## Capabilities

### New Capabilities

- `pianificazione`, `simulazione-pianificazione`, `agenda-officina`, `promemoria`.

### Modified Capabilities

- `commesse`: vincoli di pianificazione sulle fasi.

## Impact

- Migration `Pianificazione`: `LavoriPianificati`, `DispositiviNotifiche`; colonne di `FasiCommessa`, `Dipendenti`, `Aziende`,
  `RegistrazioniOre.LavoroPianificatoId`.
- Dal tag: `LavoriPianificati.cs`, `SimulazionePianificazione.cs`, `SimulatorePianificazione.cs`, `CalcoloOccupazione.cs`,
  `CalendarioDipendente.cs`, `ScrittoreICalendar.cs`, `Promemoria.cs`, `Notifiche/`, `SchedulerAuth.cs`, la pagina `pianificazione`.
- Servizi Google: Cloud Messaging e Cloud Scheduler, da abilitare sul progetto `van-management-4a492`.
- I posti in officina erano previsti in `add-fascicolo-collaudo`: stanno meglio qui, con le date delle commesse.
