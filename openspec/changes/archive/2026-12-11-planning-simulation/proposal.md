# Proposal

## Why

Oggi l'Amministratore pianifica i lavori uno alla volta direttamente sul calendario: i lavori "da fare
prima o poi" (potature, rifacimenti, manutenzioni con una scadenza) vivono a parte, su carta o in testa,
e ogni settimana va ricostruito a mano chi va dove, tenendo conto di ore disponibili, assenze, scadenze,
dipendenti più adatti e vicinanza tra i clienti. Una lista dei lavori da fare e una proposta automatica
della settimana riducono questo lavoro a una revisione.

## What Changes

- Nuova **lista lavori** (solo Amministratore): ogni voce indica cosa fare (tipo di attività e
  descrizione), cliente e indirizzo, un dipendente preferito facoltativo, la stima dell'effort in
  **ore-persona** (multiplo del passo di arrotondamento), una data di inizio non prima del e una data
  di fine entro il facoltative, e note. La voce mostra le ore già pianificate, le ore residue e lo
  stato (Da pianificare, In parte pianificato, Pianificato, Chiuso). L'Amministratore può modificarla,
  chiuderla, riaprirla ed eliminarla se nessun lavoro pianificato la usa.
- **Collegamento lavoro pianificato ↔ voce della lista**: un lavoro pianificato può indicare la voce da
  cui nasce (nuovo campo facoltativo, selezionabile anche nel modulo manuale). Le ore pianificate di una
  voce sono le durate previste dei lavori pianificati collegati non annullati, contate per ogni
  assegnato; annullare o eliminare un lavoro restituisce le ore alla voce.
- Nuova funzione **"Simula pianificazione settimana"** nella vista settimanale: il backend calcola una
  proposta per la settimana mostrata (da lunedì a venerdì, dai giorni non passati) con le voci aperte
  con ore residue, senza salvarla:
  - rispetta la capienza residua di ogni dipendente (ore al giorno − assenze − lavori già pianificati);
  - rispetta le date "non prima del" ed "entro il" e dà precedenza alle scadenze più vicine;
  - preferisce il dipendente preferito, ma se non ha capienza propone un altro dipendente;
  - una voce più grande della capienza si **spezza** su più giorni e/o più dipendenti;
  - raggruppa per **zona**: ogni dipendente in una giornata fa lavori vicini tra loro, in ordine di giro
    dalla sede, con distanze in linea d'aria dalle coordinate già salvate degli indirizzi (nessuna
    chiamata al servizio geografico a pagamento);
  - elenca le voci (o le ore) non collocate con il motivo (capienza esaurita, scadenza già passata,
    inizio dopo la settimana, indirizzo senza coordinate collocato senza criterio di zona…).
- **Anteprima e conferma**: la proposta compare come anteprima sopra la griglia con l'occupazione
  risultante; l'Amministratore può escludere singole proposte, poi **Conferma** crea in un'unica
  operazione i lavori pianificati (stato Pianificato, collegati alla voce, con ora di inizio in ordine di
  giro). Da lì si modificano a mano come oggi. **Scarta** non lascia traccia.
- La conferma rifiuta (409) una proposta diventata incompatibile nel frattempo (voce chiusa o con ore
  residue insufficienti), chiedendo di rilanciare la simulazione.
- Le anagrafiche referenziate da una voce della lista (cliente, indirizzo, tipo di attività, dipendente)
  si disattivano invece di cancellarsi.

## Capabilities

### New Capabilities
- `lista-lavori`: anagrafica dei lavori da fare con stima in ore-persona, finestra di date, dipendente
  preferito, avanzamento calcolato dai lavori pianificati collegati e stati.
- `simulazione-pianificazione`: calcolo della proposta settimanale (capienza, scadenze, preferenze,
  frazionamento, raggruppamento per zona), anteprima, esclusione di proposte e conferma.

### Modified Capabilities
- `pianificazione-lavori`: il requisito "Creazione di un lavoro pianificato" aggiunge il collegamento
  facoltativo a una voce della lista lavori; il requisito "Anagrafiche pianificate non cancellabili" si
  estende alle anagrafiche usate dalla lista lavori.

## Impact

- Backend: nuova entità `LavoroDaFare` in `Rapportini.Domain/Entita`, nuovo campo
  `LavoroPianificato.LavoroDaFareId`; nuova feature `Funzionalita/ListaLavori.cs`; simulazione in
  `Funzionalita/SimulazionePianificazione.cs` con l'algoritmo come servizio puro testabile
  (`Rapportini.Domain/Pianificazione/Simulatore*.cs`) che riusa il calcolo dell'occupazione di
  `LavoriPianificati.cs`; validatori FluentValidation; mapping nel DbContext e migration EF Core
  `AddListaLavori`; controlli di disattivazione in clienti, indirizzi, tipi di attività e dipendenti;
  test xUnit (algoritmo puro) e Testcontainers (API).
- Frontend: segmento "Lista lavori" nella schermata Pianificazione con elenco e modale della voce;
  pulsante "Simula settimana", anteprima e conferma nella vista settimanale; campo "Dalla lista lavori"
  nel modale del lavoro pianificato; `core/pianificazione.service.ts`, `core/modelli.ts`; test Vitest
  ed e2e Playwright `pianificazione-simulazione.spec.ts`.
- API: solo aggiunte, retrocompatibili (`lavoroDaFareId` facoltativo). Nessun impatto su agenda,
  feed iCalendar, interventi e importi. Nessuna nuova chiamata a Google Maps.
