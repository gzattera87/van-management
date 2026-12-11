## Context

- I lookup del rapportino (`pagine/intervento/intervento.page.ts`) e dei lavori di pianificazione (`pagine/pianificazione/lavoro-da-fare.modal.ts`, `lavoro-pianificato.modal.ts`) non usano form reattivi: sono `ion-select` con `[value]` e `(ionChange)` su `signal`, più una `ion-searchbar` con elenco di `ion-item` per il cliente, un `ion-segment` per il mezzo e chip rapide (`chipAttivita`, `chipAttrezzature`).
- Gli elenchi arrivano da due cache per azienda con ETag: `CataloghiService` (`attivita`, `attrezzature`, `mezzi`, senza prezzi) e `ClientiService` (`ClienteOperatore[]`). I `computed` dei moduli (`opzioniAttivita`, `clientiTrovati`, `attrezzatureDisponibili`, `opzioniMezzi`, `chip*`) derivano da quelle cache. `RisorsaConEtag.aggiornaLocale` salva una copia modificata (memoria + IndexedDB) azzerando l'ETag; `ClientiService` ha già `aggiungiLocale` privato.
- Le modali di creazione esistono in `pagine/anagrafiche/modali.ts` (`ModaleAttivita`, `ModaleUnitaMisura`, `ModaleAttrezzatura` con prop `elencoUnita`, `ModaleMezzo`) e `modali-clienti.ts` (`ModaleCliente`, `ModaleIndirizzo` con prop `clienteId`, `ModaleCanone`). Chiudono con ruolo `'salvato'` e restituiscono l'entità amministrativa (`TipoAttivita`, `Attrezzatura`, `Mezzo`, `UnitaMisura`, `Cliente`, `IndirizzoCliente`); in caso di errore mostrano il messaggio e restano aperte.
- Il ruolo è in `AziendaCorrenteService.amministratore()`; nel rapportino `admin()` indica invece la rotta di modifica amministrativa, non il ruolo. La rete è in `ConnessioneService.online()`.
- Riferimento: implementazione di gestione-casa (`shared/lookup-nuovo/lookup-nuovo.directive.ts`): direttiva su `ion-select` con sentinella `NUOVO = -1`, ripristino del valore, import dinamico delle modali, toast offline.

## Goals / Non-Goals

**Goals:**
- Una sola implementazione dell'apertura della modale di creazione (scelta del componente, props, controllo di rete, esito), riusata da `ion-select`, searchbar, segment e chip.
- Aggiornamento delle cache locali così tutti i `computed` esistenti vedono la nuova voce senza signal locali aggiuntivi.

**Non-Goals:**
- Nessuna modifica a backend, API, DB, permessi.
- Niente creazione da parte dell'Operatore (il suo flusso di suggerimento cliente resta com'è).
- Niente autocomplete o ricerca nuovi negli `ion-select`.

## Decisions

1. **Servizio `CreazioneInLineaService` in `shared/creazione-in-linea/`** con `crea(tipo, props?): Promise<Voce | null>`, dove `tipo` è `'cliente' | 'indirizzo' | 'attivita' | 'attrezzatura' | 'mezzo' | 'unita-misura'`.
   - Se `!connessione.online()` mostra il toast «Serve la connessione» e ritorna `null`.
   - Importa la modale con `import()` dinamico (le modali di anagrafica useranno a loro volta il lookup: un import statico creerebbe un ciclo), la apre con `ModalController.create` e attende `onWillDismiss`.
   - Con ruolo `'salvato'` aggiorna la cache (vedi 3) e ritorna la voce; altrimenti `null`.
   - Alternativa scartata: logica solo nella direttiva come in gestione-casa — qui servono anche searchbar, segment e chip, che non sono `ion-select`.

2. **Direttiva `LookupNuovoDirective` (`ion-select[appLookupNuovo]`)** per gli `ion-select`, con sentinella `NUOVO = -1` (gli id sono IDENTITY positivi). Il template ospite aggiunge in coda `@if (azienda.amministratore()) { <ion-select-option [value]="nuovo">+ Nuovo…</ion-select-option> }`.
   - I moduli ospiti usano `(ionChange)` su signal, non `NgControl`: la direttiva ascolta `ionChange` sull'host ed espone l'output `scelto` con il valore da applicare. Il template ospite sostituisce `(ionChange)="x.set($event.detail.value)"` con `(scelto)="x.set($event)"`.
   - Valore normale → `scelto.emit(valore)` e lo ricorda come precedente. Valore `NUOVO` → riporta `el.value` al precedente, chiama `CreazioneInLineaService.crea`, e se ottiene una voce emette `scelto.emit(voce.id)`. Il gestore ospite non vede mai la sentinella.
   - Per `[multiple]` (attività comprese nel Canone) la sentinella viene tolta dall'array, e al salvataggio l'id creato si aggiunge alla selezione.
   - Input: `appLookupNuovo` = tipo, `lookupProprieta` = props della modale (es. `{ clienteId }`, `{ elencoUnita }`).
   - Alternativa scartata: gestire la sentinella in ogni `ionChange` ospite (≈10 campi, facile dimenticare il ripristino).

3. **Aggiornamento cache** (metodi pubblici nuovi):
   - `CataloghiService.aggiungiAttivita(a: TipoAttivita)`, `aggiungiAttrezzatura(a: Attrezzatura, siglaUnita: string)`, `aggiungiMezzo(m: Mezzo)`: mappano sul formato senza prezzi (`{id, nome}`, `{id, nome, tipoCosto, unitaMisura}`, `{id, nome, targa}`), accodano rispettando l'ordine dell'elenco (in coda, come l'ordinamento manuale delle anagrafiche) e chiamano `aggiornaLocale`.
   - `ClientiService.aggiungiCliente(c: Cliente)` e `aggiungiIndirizzo(clienteId, i: IndirizzoCliente)`: mappano su `ClienteOperatore`/`IndirizzoOperatore` (solo indirizzi attivi; `indirizzoCompleto`, coordinate, note di accesso) e riusano `aggiungiLocale` (ordinamento per nome).
   - Unità di misura: non è in una cache; la modale Attrezzatura aggiunge la nuova unità al proprio `elencoUnita` (diventa un `signal`) e la pagina Anagrafiche rilegge gli elenchi a ogni chiusura della modale Attrezzatura (anche annullata), così un'unità creata e poi abbandonata compare comunque.
   - Attività nel Canone: `ModaleCanone.attivita` è già un `signal`; si accoda la nuova attività.

4. **Visibilità**: tutte le opzioni di creazione sono dentro `@if (azienda.amministratore())`. Nel rapportino il campo «Aggiungi» attrezzatura si mostra anche con elenco vuoto se Amministratore.

5. **Controlli non `ion-select`** (usano direttamente il servizio):
   - Ricerca cliente: `ion-item` «+ Nuovo cliente» dopo i risultati (anche dopo «Nessun cliente trovato»); apre `ModaleCliente` con nuova prop `nomeIniziale` = testo cercato; al salvataggio chiama lo `scegliCliente(...)` esistente con il `ClienteOperatore` mappato (che sceglie l'indirizzo predefinito).
   - Indirizzo: oggi l'`ion-select` compare solo con più di un indirizzo; per l'Amministratore compare anche con un solo indirizzo, così «+ Nuovo…» è raggiungibile. Props `{ clienteId }`; al salvataggio si imposta `indirizzoId`.
   - Mezzo: `ion-segment-button` «+» (`value="nuovo"`) dopo i mezzi; su scelta si ripristina il valore e al salvataggio si imposta `'m' + id`.
   - Chip: chip outline «+ Nuova» in fondo a `chip-attivita` e `chip-attrezzature`; al salvataggio chiamano `aggiungiAttivita(id)` / `aggiungiAttrezzatura(id)` esistenti.

6. **Modali sovrapposte**: Ionic supporta modale su modale (lavori di pianificazione, modali di anagrafica). Il nesting (es. Attrezzatura → Unità di misura dal rapportino) è ammesso.

7. **Effetti collaterali esistenti**: la scelta via lookup passa dagli stessi metodi ospite (`aggiornaRiga`, `scegliCliente`, `indirizzoId.set`, `mezzo.set`), quindi bozza automatica, ricalcolo dei suggerimenti e proposta di durata si comportano come per una scelta manuale.

8. **API usate** (tutte esistenti, sotto `/api/v1/aziende/{aziendaId}/admin`, policy Amministratore):

   | Voce | Metodo e path | Request | Response |
   |---|---|---|---|
   | Cliente | `POST /clienti` | `ClienteInput` con `indirizzi[0]` predefinito | `Cliente` |
   | Indirizzo | `POST /clienti/{clienteId}/indirizzi` | `IndirizzoInput` | `IndirizzoCliente` |
   | Attività | `POST /tipi-attivita` | `TipoAttivitaInput` | `TipoAttivita` |
   | Attrezzatura | `POST /attrezzature` | `AttrezzaturaInput` | `Attrezzatura` |
   | Mezzo | `POST /mezzi` | `MezzoInput` | `Mezzo` |
   | Unità di misura | `POST /unita-misura` | `UnitaMisuraInput` | `UnitaMisura` |

   Nessuna tabella, colonna o calcolo di importi cambia.

## Risks / Trade-offs

- [Sentinella che finisce nello stato ospite] → la direttiva espone `scelto` e non inoltra mai `NUOVO`; test dedicato.
- [Ripristino del valore di `ion-select` non controllato da form] → la direttiva reimposta `el.value` al precedente prima di aprire la modale; test che verifica il valore visualizzato dopo annullamento.
- [Cache con ETag azzerato] → il prossimo `carica()` rilegge tutto dal server: un giro di rete in più, accettabile.
- [Prezzi nel rapportino] → le entità admin restituite dalle modali contengono prezzi, ma vengono mappate sul formato senza prezzi prima di entrare nelle cache condivise con l'Operatore (stesso dispositivo, altra azienda o altro utente).
- [Indirizzo select mostrato con un solo indirizzo per l'Amministratore] → leggero cambio di layout solo per l'Amministratore; l'Operatore vede il testo come oggi.
- [Rapportino in modifica amministrativa (`mese/intervento/:id`)] → stesso comportamento; dove il modulo disabilita già i campi (proposta in corso, mese Chiuso) l'opzione segue lo stato del campo e non è raggiungibile.
