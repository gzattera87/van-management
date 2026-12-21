# Design

## Context

- Il menu è un `ion-menu` dentro un `ion-split-pane` in `shell.page.ts`; il pannello è fisso
  affiancato da 992 px (`when="lg"`) solo in Gestione, a comparsa altrove.
- L'importazione ha un motore generico (`MotoreImportazione`) e un tracciato per anagrafica
  (`ITracciato<T>`); le rotte sono registrate in `ImportazioniEndpoints`, il gruppo
  Gestione per Amministratore e Ufficio, i dipendenti con policy `Amministratore`.
  Lato client `ANAGRAFICHE` in `importazioni.service.ts` e la guardia `importazionePermessa`
  (oggi solo `dipendenti` è riservata all'Amministratore).
- Il tracciato articoli già gestisce il percorso «Categoria / Sottocategoria» e la creazione delle
  categorie mancanti: la logica va condivisa, non duplicata.
- Aliquote e tipi si creano solo dall'Amministratore (`/admin`); le categorie da Gestione.

## Goals / Non-Goals

**Goals:** menu comprimibile con scelta persistente; «Indietro» nelle unità; tre tracciati
nel motore esistente, con le stesse regole di validazione della creazione dall'app.

**Non-Goals:** importare l'aliquota predefinita o l'ordine; esportare; aggiornare elementi
esistenti (l'import crea soltanto); comprimere il menu in Officina o sotto 992 px.

## Decisions

1. **Compressione: `when` dinamico.** Un signal `menuCompresso` (letto/scritto in
   `localStorage`, chiave dedicata) alimenta `[when]="area()==='gestione' && !menuCompresso() ? 'lg' : false"`.
   Compresso, lo split pane si disattiva e il menu resta disponibile come comparsa tramite
   `ion-menu-button`. Il pulsante di compressione/riapertura (icona, `aria-label`) è nella
   barra, visibile solo da 992 px in Gestione, con `data-testid="comprimi-menu"`.
   Alternativa scartata: CSS che nasconde il menu, perché lascia il pane e i suoi margini.
   Alternativa scartata: salvare la scelta sul server (inutile: dipende dal dispositivo).
2. **«Indietro» nelle unità**: stessa struttura delle aliquote (`ion-buttons` + `ion-back-button`,
   `defaultHref="/gestione/configurazione"`), per coerenza e non per un nuovo componente.
3. **Categorie**: estrarre dal `TracciatoArticoli` il parsing/validazione del percorso e la
   costruzione dell'indice delle categorie in un helper condiviso usato da entrambi i tracciati.
   Colonna unica «Categoria»; chiave di unicità = percorso in minuscolo; superiori mancanti
   creati prima dei figli, ordine in coda con `ProssimoOrdineAsync`.
4. **Tipi di lavorazione**: `PreparaAsync` carica le aliquote attive (codice → id) e la
   predefinita; validazione con `TipoLavorazioneValidator`; creazione come `POST` (ordine in coda).
   Chiave: nome in minuscolo tra gli attivi.
5. **Aliquote IVA**: validazione con `AliquotaIvaValidator`; `Natura` come scelta/suggerimento
   dall'elenco `NatureIva`; `Predefinita = false`; chiave: codice tra le attive.
6. **Permessi**: i tracciati di aliquote e tipi in un gruppo `Policy.Amministratore` come i
   dipendenti; categorie nel gruppo Gestione. Lato client `importazionePermessa` consulta una
   proprietà `soloAmministratore` in `ANAGRAFICHE` invece del confronto con `'dipendenti'`.
7. **Pulsante «Importa da Excel»** (`data-testid="importa-excel"`) negli elenchi, come in unità
   di misura; in aliquote e tipi solo se `azienda.amministratore()`.

## Risks / Trade-offs

- [Categoria creata a metà] → la conferma è già tutto-o-niente in una transazione.
- [Aliquote duplicate tra anteprima e conferma] → la conferma rivalida e risponde 400 (come per le altre).
- [Menu compresso e utente smarrito] → il menu a comparsa resta raggiungibile dalla barra.
- [Condivisione col tracciato articoli può rompere l'import articoli] → i test esistenti degli
  articoli restano e devono passare invariati.
