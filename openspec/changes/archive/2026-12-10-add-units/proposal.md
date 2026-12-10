# Proposal

## Why

Oggi l'unità di misura di attrezzature e materiali è un testo libero (max 15 caratteri) scritto
a mano nel modulo e nel modello Excel: la stessa unità finisce scritta in modi diversi ("pz",
"Pz", "pezzi", "m3", "m³"), e i report per cliente e i riepiloghi raggruppano o mostrano
quantità con sigle incoerenti. Serve un elenco di unità gestito dall'Amministratore, da cui
scegliere invece di scrivere.

## What Changes

- Nuova anagrafica **Unità di misura** per azienda, gestita dall'Amministratore: sigla
  (obbligatoria, max 15, unica tra le attive senza distinzione di maiuscole), descrizione
  facoltativa (es. "metro cubo"), ordine di visualizzazione e attivo. CRUD sotto
  `/api/v1/aziende/{aziendaId}/admin/unita-misura`, con riordino ed eliminazione che diventa
  disattivazione se l'unità è usata da un'attrezzatura.
- L'unità **"h" (ore)** è un'unità **di sistema**: creata per ogni azienda, non modificabile,
  non eliminabile né disattivabile. Le attrezzature a costo Orario la usano sempre.
- **BREAKING (API)**: l'attrezzatura fa riferimento all'unità con `unitaMisuraId` (FK alla
  nuova tabella) invece del testo `unitaMisura`. La richiesta di creazione/modifica riceve
  `unitaMisuraId` (obbligatorio per Unitario, ignorato per Orario); un'unità di un'altra
  azienda, disattivata (per un nuovo valore) o "h" per un costo Unitario → 400.
  Le risposte di lettura (catalogo admin, cataloghi operatore, interventi, report PDF/Excel)
  continuano a esporre `unitaMisura` con la sigla, quindi app offline, interventi e report non
  cambiano formato.
- Il modulo dell'attrezzatura sostituisce il campo di testo con una scelta tra le unità
  attive; la scheda Anagrafiche ha un nuovo segmento **Unità** (elenco, ricerca, riordino,
  modale di modifica).
- Ogni nuova azienda riceve le unità iniziali: h (sistema), pz, sacco, viaggio, m³, kg, l, m.
- **Migrazione dati**: per ogni azienda si crea "h" e un'unità per ogni testo distinto già
  usato dalle attrezzature (unificando le varianti che differiscono solo per maiuscole e spazi);
  le attrezzature vengono collegate e la colonna di testo è rimossa.
- **Import Excel** (change `add-excel-import`): la colonna "Unità di misura" del modello
  attrezzature propone a tendina le sigle attive; una sigla non presente tra le unità attive
  rende la riga in Errore ("Unità di misura sconosciuta"). Nuovo modello importabile per le
  unità di misura stesse.

## Capabilities

### New Capabilities
- `unita-misura`: anagrafica delle unità di misura dell'azienda (sigla, descrizione, ordine,
  attivo), unità di sistema "h", unità iniziali, disattivazione se in uso.

### Modified Capabilities
- `attrezzature`: l'unità di misura si sceglie dall'anagrafica (riferimento) invece di essere
  scritta liberamente; validazione dell'appartenenza e dello stato dell'unità.
- `import-excel`: l'unità del modello attrezzature deve esistere tra le unità attive;
  nuovo modello per l'importazione delle unità di misura. (Richiede che `add-excel-import` sia
  archiviato prima: la spec `import-excel` deve esistere in `openspec/specs/`.)

## Impact

- **Dipendenza**: da implementare dopo il merge e l'archiviazione di `add-excel-import`; il
  branch `add-units` parte da `main` aggiornato.
- **Database**: nuova tabella `UnitaMisura` (con `AziendaId`, FK composita da `Attrezzature`),
  migration con trasformazione dei dati esistenti; rimozione di `Attrezzature.UnitaMisura` e del
  check `CK_Attrezzature_UnitaOraria`, sostituito dalla regola equivalente sull'Id.
- **Backend**: `Rapportini.Domain` (entità `UnitaMisura`, `TipoAnagrafica.UnitaMisura`),
  `RapportiniDbContext`, `Funzionalita/Anagrafiche.cs` (endpoint e validatore attrezzature),
  `IVerificaUtilizzo`, `DatiInizialiAzienda`, `Impostazioni.cs` (cataloghi), `Interventi.cs`,
  `ReportClienti.cs`, `Importazioni/TracciatiAnagrafiche.cs` + motore per le tendine dinamiche,
  `Program.cs`.
- **Frontend**: `core/modelli.ts`, `core/anagrafiche.service.ts`, `pagine/anagrafiche/`
  (segmento Unità, modale unità, modale attrezzatura con select), import della nuova anagrafica.
- **Test**: xUnit (anagrafiche, attrezzature, migrazione, import), Vitest, Playwright
  (`anagrafiche.spec.ts`, mock con `unitaMisuraId`).
