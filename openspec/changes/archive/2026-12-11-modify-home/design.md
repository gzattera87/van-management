# Design

## Context

La shell ([shell.page.ts](../../../frontend/src/app/pagine/shell/shell.page.ts)) costruisce `ion-tab-bar` dal
`computed` `schede()`, in base a ruolo e `registraOre`. Le rotte delle funzioni sono figlie piatte della shell
(`/storico`, `/mese`, `/mese/cliente/:clienteId`, ...), protette da `soloAmministratore` dove serve.

`ion-tabs` seleziona la scheda dal primo segmento dell'URL e tiene una pila di pagine per ogni segmento. Una rotta il
cui primo segmento non corrisponde a un pulsante lascia la barra senza selezione. Il backend genera link a
`/mese?azienda={id}` (`Promemoria.LinkMese`).

Nessuna entità, tabella o endpoint è toccato, e non ci sono importi da calcolare.

## Goals / Non-Goals

**Goals:** barra con al massimo quattro schede, leggibile da 360 px; nessuna modifica agli indirizzi esistenti.

**Non-Goals:** ridisegnare le pagine raggiunte da "Gestione"; cambiare il menu laterale, la scheda iniziale o la
navigazione dell'Operatore; mostrare contatori o riepiloghi nella pagina "Gestione".

## Decisions

### Pagina elenco `/gestione`

Nuovo componente standalone `pagine/gestione/gestione.page.ts`: `ion-header` con titolo "Gestione" e `ion-list` di
quattro voci con icona (le stesse delle schede attuali), `routerLink` e `routerDirection="root"`,
`data-testid="gestione-<segmento>"`. Rotta con `canActivate: [soloAmministratore]`.

Alternative scartate: un `ion-popover` o action sheet dalla barra (non ha un indirizzo né una pagina a cui tornare);
le voci nel menu laterale (l'utente ha chiesto una scheda).

### Indirizzi invariati e selezione impostata dalla shell

La shell tiene un unico elenco dei segmenti dell'area (`storico`, `mese`, `dashboard`,
`anagrafiche`) con etichetta e icona, usato anche dalla pagina "Gestione". Su `(ionTabsDidChange)`, se il ruolo
corrente è Amministratore e il segmento è nell'elenco, imposta `selectedTab = 'gestione'` sull'`ion-tab-bar`.
L'evento arriva dopo l'assegnazione interna di Ionic, anche al primo caricamento; le navigazioni dentro la stessa pila
(`/mese` → `/mese/cliente/5`) non la modificano.

Toccando "Gestione" da `/mese`, la pila attiva è `mese`, diversa da `gestione`: Ionic porta all'ultima pagina della
pila `gestione`, che è sempre l'elenco. Il comportamento richiesto si ottiene senza codice aggiuntivo.

Alternativa scartata: spostare le rotte sotto `/gestione/...`. La selezione sarebbe automatica, ma richiederebbe
redirect per notifiche già inviate e segnalibri, una modifica al backend, l'aggiornamento di tutte le navigazioni
interne e dei test, e un percorso diverso per lo Storico dell'Operatore.

### Etichetta "Pianificazione" per intero

A 360 px ogni scheda è larga 90 px e "Pianificazione" è l'etichetta più lunga: con la spaziatura predefinita di Ionic
potrebbe essere troncata. La shell riduce la spaziatura orizzontale dei pulsanti (`--padding-start`, `--padding-end`);
un e2e confronta larghezza del testo e spazio disponibile. Se non bastasse, si riduce il corpo dell'etichetta.
Alternativa scartata: abbreviare in "Piano", perché il nome richiesto è "Pianificazione".

### Stessa barra su ogni larghezza

Nessun layout condizionale per desktop o tablet: un solo comportamento da mantenere e provare.

## Risks / Trade-offs

- [Un tocco in più per Storico, Mese, Dashboard e Anagrafiche] → accettato: è il costo di una barra leggibile; "Oggi" e
  "Pianificazione" restano diretti.
- [La selezione dipende dall'ordine degli eventi di `ion-tabs`, che un aggiornamento di Ionic può cambiare] → e2e che
  controlla la scheda selezionata sia navigando sia aprendo l'URL diretto.
- [`add-planner` modifica lo stesso requisito] → archiviarlo prima di `modify-home`; il delta di questo change parte
  già dal suo testo.
- [La specifica principale non cita ancora "Dashboard" tra le schede] → il requisito riscritto la include.

## Migration Plan

Solo rilascio del frontend; per tornare indietro basta il rilascio precedente. Il service worker aggiorna la PWA al
riavvio.
