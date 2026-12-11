# Proposal

## Why

Oggi, per spostare un lavoro pianificato a un altro giorno o a un'altra persona, l'Amministratore deve aprire il modulo del lavoro, cambiare data o dipendenti e salvare: tre-quattro tocchi per ogni lavoro, proprio nel momento (maltempo, assenza improvvisa, simulazione da ritoccare) in cui di lavori da spostare ce ne sono molti. Trascinare la voce nella settimana è il gesto naturale e rende visibile subito l'effetto sull'occupazione.

## What Changes

- **Griglia settimanale (schermo largo)**: ogni lavoro si può trascinare dalla cella *dipendente × giorno* a un'altra cella.
  - Stessa riga, altro giorno → il lavoro cambia data (tutto il lavoro, con tutti i suoi assegnati).
  - Altra riga, stesso giorno → il dipendente di origine viene sostituito da quello di destinazione; gli altri assegnati restano.
  - Altra riga e altro giorno → entrambe le cose in un'unica operazione.
- **Elenco per giorno (telefono)**: con una pressione prolungata il lavoro si trascina sull'intestazione di un altro giorno della settimana e cambia data; il cambio di persona resta dal modulo di modifica.
- **Lavoro di squadra**: se lo spostamento cambia la data di un lavoro con più assegnati, prima di salvare compare una conferma che nomina i colleghi coinvolti («Il lavoro si sposta anche per Marco»).
- **Non trascinabili**: lavori Annullati, lavori con almeno un intervento collegato (già svolti da qualcuno), le proposte dell'anteprima di simulazione; durante l'anteprima il trascinamento è disattivato.
- **Destinazioni rifiutate**: cella di un dipendente già assegnato a quel lavoro; dipendente disattivato o che non registra le ore (non compare comunque nella griglia).
- Dopo lo spostamento la vista e l'occupazione si aggiornano e un avviso «Lavoro spostato» offre **Annulla** per tornare alla situazione di prima.
- I dipendenti coinvolti ricevono le stesse notifiche già previste per un lavoro assegnato, spostato o tolto.
- **Nuova API** `POST /api/v1/aziende/{aziendaId}/admin/lavori-pianificati/{id}/sposta` con `{ data, daDipendenteId?, aDipendenteId? }`: spostamento atomico che non richiede di rinviare tutto il lavoro e rifiuta con 409 una vista non più aggiornata.
- Fuori ambito: trascinamento nella vista mensile, nella Lista e tra settimane diverse; cambio dell'ora di inizio; trascinamento delle proposte della simulazione.

## Capabilities

### New Capabilities
<!-- nessuna -->

### Modified Capabilities
- `pianificazione-lavori`: nuovo requisito sullo spostamento dei lavori per trascinamento nella vista settimanale (cambio di giorno e/o di dipendente), con la relativa API e le regole su lavori non spostabili e destinazioni non ammesse.

## Impact

- Backend: `backend/src/Rapportini.Api/Funzionalita/LavoriPianificati.cs` (nuovo endpoint `sposta`, request e validatore; riuso di `BloccaAsync`, `Istantanea`, `NotificaAsync`); test di integrazione in `Rapportini.Tests`.
- Frontend: nuova dipendenza `@angular/cdk` (modulo `drag-drop`, supporto touch e mouse); `pagine/pianificazione/pianificazione.page.ts` (drop list per cella e per giorno, conferma, avviso con Annulla); `core/pianificazione.service.ts` (metodo `sposta`) e `core/modelli.ts`; test Vitest ed e2e Playwright della pianificazione.
- Nessuna modifica al database.
