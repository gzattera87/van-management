# Design

## Context

- `pagine/oggi/oggi.page.ts`: il "+" è un `ion-fab` con `ion-fab-list` a due pulsanti
  (`nuovo-intervento` → `router.navigate(['/oggi','nuovo'], { data })`,
  `nuova-assenza` → `ModalController` con `ModaleAssenza`). La modale si usa anche per
  modificare un'assenza esistente (tocco sulla card).
- `pagine/intervento/intervento.page.ts`: pagina instradata (`/oggi/nuovo`,
  `/oggi/:id`, `/mese/intervento/:id` con `data: { admin: true }`), stato in signal,
  inizializzazione in `ionViewWillEnter` da route e query param (`data`, `lavoro`,
  `proposta`, `coda`), "Salva" nell'`ion-footer`, bozza automatica e proposta del
  cliente vicino in `preparaNuovo()`.
- `pagine/oggi/modale-assenza.ts`: modulo dell'assenza (tipo, giornata intera/ore,
  "fino al", nota) con "Annulla"/"Salva" nell'header e chiusura via
  `modal.dismiss(r, 'salvato' | 'eliminato')`.

## Goals / Non-Goals

**Goals:**
- Un tocco su "+" porta al modulo di intervento; un tocco in più alle assenze.
- Riuso dei due moduli esistenti senza duplicarne la logica.

**Non-Goals:**
- Nessuna modifica ai campi, alle validazioni o alle API di interventi e assenze.
- La modifica di un'assenza esistente resta nella modale.
- Nessuna scheda nelle altre aperture del modulo di intervento (lavoro pianificato,
  proposta, coda, notifica, modifica, area amministrativa).

## Decisions

### 1. Le schede vivono nella pagina Intervento, su una rotta dedicata `/oggi/aggiungi`

Nuova rotta `{ path: 'oggi/aggiungi', loadComponent: intervento, data: { schede: true } }`,
sullo stesso modello di `data: { admin: true }`. La pagina legge il flag in
`ionViewWillEnter` (`schede` signal) e, solo se vero e `nuovo()`, mostra sotto il
titolo un `ion-segment` con "Attività" (valore predefinito) e "Ferie o permessi"
(`data-testid="scheda-attivita"` / `"scheda-assenza"`). `/oggi/nuovo` resta invariata
per "Registra", proposte, coda e notifiche.

- *Alternativa scartata*: una nuova pagina contenitore con i due moduli come figli.
  La pagina Intervento si inizializza in `ionViewWillEnter`, che Ionic non chiama sui
  componenti annidati: andrebbe rifattorizzata tutta, con rischio sulla bozza,
  l'offline e lo sblocco biometrico.
- *Alternativa scartata*: dedurre le schede dall'assenza di query param su
  `/oggi/nuovo`. Fragile: la notifica del promemoria apre lo stesso URL senza
  parametri e non deve mostrare le schede.

### 2. Il modulo dell'assenza diventa un componente riusabile

Da `ModaleAssenza` si estrae `ModuloAssenza` (`pagine/oggi/modulo-assenza.ts`) con il
solo contenuto del modulo (giorno, chip dei tipi, giornata intera, "fino al", stepper,
nota, errore, elimina) e la logica (`richiesta()`, `salva()`, `elimina()`), che
emette l'esito (`esito` output: `{ ruolo: 'salvato' | 'eliminato', dato }`) invece di
chiudere la modale. `ModaleAssenza` mantiene header "Annulla"/"Salva" e chiude la
modale sull'esito: per l'utente la modale di modifica non cambia.

Nella scheda "Ferie o permessi" la pagina Intervento mostra `<app-modulo-assenza>`
al posto del contenuto e del footer dell'intervento, con un footer "Salva"
(`data-testid="salva-assenza"`) che chiama `salva()` del modulo tramite
`viewChild`. Il contenuto della scheda "Attività" si nasconde con `@if` ma il suo
stato è nei signal della pagina, quindi passare da una scheda all'altra non perde
nulla (bozza compresa).

- *Alternativa scartata*: aprire la modale dell'assenza al cambio di scheda. Sarebbe
  di nuovo un passaggio a due livelli, cioè proprio ciò che il change toglie.

### 3. Giorno, conferma e ritorno

Il giorno dell'assenza è il `data` passato dalla scheda Oggi (come oggi per la
modale). Dopo il salvataggio la pagina mostra lo stesso toast di Oggi (testo
calcolato da una funzione condivisa estratta da `OggiPage.moduloAssenza`, es.
`messaggioAssenzeSalvate` in `core/assenze.service.ts`) e torna con
`nav.navigateBack(['/oggi'], { queryParams: { data } })`; Oggi ricarica in
`ionViewWillEnter`. Il passo delle durate arriva da `passo()` della pagina
(cataloghi già caricati).

### 4. Il "+" di Oggi

`ion-fab` con un solo `ion-fab-button` (`data-testid="nuovo"`) che naviga a
`/oggi/aggiungi?data=<giornata>`; si rimuovono `ion-fab-list`, gli stili relativi e
`nuovaAssenza()`. Le condizioni di visibilità (mese modificabile, giorno non futuro)
non cambiano.

## Risks / Trade-offs

- [Titolo e header della pagina mescolano i due moduli] → il titolo segue la scheda
  ("Nuovo intervento" / "Nuova assenza"); il tasto indietro sostituisce "Annulla".
- [La bozza automatica potrebbe scattare mentre si è sulla scheda assenze] → la bozza
  dipende solo dai signal dell'intervento, che non cambiano sulla scheda assenze.
- [e2e che toccano `nuovo-intervento`/`nuova-assenza`] → aggiornati nello stesso
  change; `nuovo` resta il testid del "+".
- [Assenza senza rete] → comportamento invariato: l'errore compare nel modulo come
  oggi nella modale.

## Migration Plan

Solo frontend: deploy della PWA. Rollback con il revert del commit.
