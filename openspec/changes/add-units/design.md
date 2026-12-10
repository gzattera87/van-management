# Design

## Context

- Motivazioni in `proposal.md`; requisiti in `specs/unita-misura`, `specs/attrezzature`,
  `specs/import-excel`.
- Stato attuale: `Attrezzatura.UnitaMisura` è `varchar(15) NOT NULL`, scritta dal client
  (`AttrezzaturaRequest.UnitaMisura`), forzata a `"h"` per `TipoCosto.Orario`
  (`Attrezzatura.UnitaOraria`) e protetta dal check `CK_Attrezzature_UnitaOraria`.
- La sigla è letta "dal vivo" dall'attrezzatura (non è storicizzata negli utilizzi) in:
  `CatalogoAttrezzatura` (`Impostazioni.cs`), `UtilizzoDto`/`UtilizzoAdminDto`
  (`Interventi.cs`), `ReportClienti.cs` → `ReportFile.cs` (PDF ed Excel), seed
  `DatiInizialiAzienda`, tracciato import `TracciatoAttrezzature`.
- Frontend: testo libero in `ModaleAttrezzatura` (`modali.ts`); la sigla è solo mostrata in
  `anagrafiche.page.ts`, `intervento.page.ts` (che deduce `tipoCosto` da `unitaMisura === 'h'`),
  `oggi.page.ts`, `mese-interventi.page.ts`, `coda.service.ts` (offline).
- Il change `add-excel-import` (motore `Importazioni/`, `ITracciato<T>`, `ColonnaModello` con
  `Scelte` statiche e controllo stretto in lettura) deve essere già su `main`.

## Goals / Non-Goals

**Goals:**
- Unità come anagrafica per azienda, con riferimento per Id dall'attrezzatura (convenzioni:
  PK identity, `IDiAzienda`, FK composita).
- Nessun cambiamento di formato per le letture (`unitaMisura` resta la sigla): offline,
  interventi e report non vanno toccati se non nella proiezione.
- Migrazione dei dati esistenti senza perdita.

**Non-Goals:**
- Storicizzare la sigla negli utilizzi dei mesi chiusi (vedi Rischi).
- Conversioni tra unità, decimali ammessi per unità, unità per i tipi di attività o i mezzi.
- Creazione automatica di unità dall'import delle attrezzature (decisione utente: riga in Errore).

## Decisions

### D1. Modello dati

Nuova entità `UnitaMisura : IDiAzienda, IConAudit` (Domain, file `Anagrafiche.cs`), tabella
`"UnitaMisura"`, DbSet `UnitaMisura`:

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int | PK, identity by default |
| AziendaId | int | NOT NULL, FK → Aziende (Restrict) |
| Sigla | varchar(15) | NOT NULL |
| Descrizione | varchar(60) | NULL |
| Ordine | smallint | NOT NULL default 0 |
| Sistema | boolean | NOT NULL default false |
| Attivo | boolean | NOT NULL default true |
| CreatoIl, ModificatoIl | timestamptz | audit |

- Alternate key `(AziendaId, Id)` per la FK composita.
- `UNIQUE ("AziendaId", lower("Sigla")) WHERE "Attivo"` via SQL nella migration (come
  `IX_TipiAttivita_AziendaId_Nome`). Il controllo applicativo usa `ToLower()` sulla sigla
  già `Trim()`-ata e risponde 409 con `NomeDuplicato`.
- `UNIQUE ("AziendaId") WHERE "Sistema"`: una sola unità di sistema per azienda.
- Check `CK_UnitaMisura_Sistema`: `NOT "Sistema" OR ("Attivo" AND "Sigla" = 'h')`.
- `Attrezzatura`: rimossa la proprietà `string UnitaMisura`; aggiunte `int UnitaMisuraId`
  (NOT NULL) e la navigazione `UnitaMisura? UnitaMisura`. FK composita
  `(AziendaId, UnitaMisuraId) → UnitaMisura(AziendaId, Id)`, `OnDelete Restrict`, indice
  `(AziendaId, UnitaMisuraId)`. Rimosso `CK_Attrezzature_UnitaOraria`.
- La costante `Attrezzatura.UnitaOraria = "h"` passa a `UnitaMisura.SiglaOre = "h"`.
- `TipoAnagrafica.UnitaMisura`; `VerificaUtilizzoInterventi`:
  `UnitaMisura => db.Attrezzature.AnyAsync(a => a.UnitaMisuraId == id)` (attive e non: un'unità
  di un'attrezzatura disattivata si disattiva comunque, non si cancella).

Alternativa scartata: tenere la colonna di testo su `Attrezzatura` e validarla contro
l'anagrafica. Più semplice da migrare, ma rinominare un'unità lascerebbe le attrezzature con
la vecchia sigla e non rispetta la convenzione "riferimento = FK".

Regola "Orario ↔ h": non esprimibile con un check (tabelle diverse); la garantisce il codice:
per `Orario` l'endpoint e l'import assegnano l'Id dell'unità `Sistema` dell'azienda.

### D2. Endpoint dell'anagrafica

Gruppo `admin.MapGroup("/unita-misura").MapUnitaMisura()` in `Program.cs` (policy
Amministratore → 403 Operatore; filtro membro → 404). Stesso schema di tipi di attività e
attrezzature in `Funzionalita/Anagrafiche.cs`, riusando `SalvaAsync`, `ProssimoOrdineAsync`,
`EliminaAsync`, `RiordinaAsync`.

```
UnitaMisuraDto(int Id, string Sigla, string? Descrizione, short Ordine, bool Sistema, bool Attivo)
UnitaMisuraRequest(string Sigla, string? Descrizione, bool? Attivo)
UnitaMisuraValidator: Sigla NotEmpty, MaxLength(15) (dopo Trim); Descrizione MaxLength(60)
```

| Metodo | Path (sotto `/api/v1/aziende/{aziendaId}/admin`) | Esito |
|---|---|---|
| GET | `/unita-misura` | 200 `UnitaMisuraDto[]` ordinate per Ordine, Sigla (attive e non) |
| POST | `/unita-misura` | 201 `UnitaMisuraDto` · 400 · 409 sigla attiva duplicata |
| PUT | `/unita-misura/{id}` | 200 · 400 (validazione, oppure `Sistema` → "L'unità delle ore non è modificabile") · 404 · 409 |
| DELETE | `/unita-misura/{id}` | 204 cancellata · 200 `{ disattivato: true }` se in uso · 400 se `Sistema` · 404 |
| PUT | `/unita-misura/ordine` | 204 · 400 Id sconosciuti (`OrdineRequest`) |

Descrizione vuota → `null`. Nuove unità con `Ordine` in coda, `Sistema = false`.

### D3. Attrezzature

```
AttrezzaturaRequest(string Nome, TipoCosto TipoCosto, decimal? Costo, int? UnitaMisuraId, bool? Attivo)
AttrezzaturaDto(int Id, string Nome, TipoCosto TipoCosto, decimal Costo,
                int UnitaMisuraId, string UnitaMisura, short Ordine, bool Attivo)
```

- Validatore: `UnitaMisuraId` NotNull quando `Unitario` (messaggio invariato "L'unità di misura
  è obbligatoria per i costi unitari").
- `SalvaAttrezzaturaAsync`:
  - `Orario` → `UnitaMisuraId` = Id dell'unità `Sistema` (ignora quanto ricevuto);
  - `Unitario` → carica l'unità con il query filter dell'azienda: assente (inesistente o di
    altra azienda) → 400 `unitaMisuraId` "Unità di misura non trovata"; `Sistema` → 400
    "Per un costo a ore scegli il tipo Orario"; non attiva e diversa dall'unità attuale
    dell'attrezzatura → 400 "Unità di misura disattivata".
- Le letture proiettano `x.UnitaMisura!.Sigla` in `unitaMisura`: `GET /admin/attrezzature`,
  `CatalogoAttrezzatura` (forma JSON invariata), `UtilizzoDto`/`UtilizzoAdminDto`
  (`u.Attrezzatura.UnitaMisura.Sigla`), `ReportClienti.cs`. EF traduce la navigazione in JOIN.

Importi: invariati (`Importo = round(Quantita × CostoApplicato, 2, AwayFromZero)`); l'unità
non entra nel calcolo.

### D4. Dati iniziali

`DatiInizialiAzienda.Unita = [("h", "ore", Sistema), ("pz","pezzo"), ("sacco",null),
("viaggio",null), ("m³","metro cubo"), ("kg","chilogrammo"), ("l","litro"), ("m","metro")]`.
`CreaAsync`: se l'azienda non ha unità le crea (Ordine = indice) e salva; poi, se il catalogo
attrezzature è vuoto, crea le attrezzature di esempio risolvendo la sigla
(`Conferimento verde` → viaggio, `Terriccio` → sacco, Orarie → h). Idempotente come oggi.

### D5. Migration `UnitaMisura`

`Up`, in un'unica migration (EF genera lo schema, SQL a mano per i dati):
1. `CREATE TABLE "UnitaMisura"` + indici/check di D1.
2. Per ogni `Aziende.Id`: `INSERT` di `h` (Sistema, Ordine 0, descrizione "ore").
3. Unità dai dati: per azienda, gruppi `lower(trim("UnitaMisura"))` delle attrezzature con
   `TipoCosto = 2` e valore diverso da `h`; sigla = `trim()` della variante dell'attrezzatura
   con Id minore; Ordine 1.. per Id minore del gruppo.
4. Unità iniziali mancanti (D4) in coda, saltando quelle con `lower(Sigla)` già presente.
5. `ADD COLUMN "UnitaMisuraId" int NULL`; `UPDATE` con join su
   `(AziendaId, lower(trim(UnitaMisura)))`; le Orarie (e le eventuali Unitarie con "h") → unità
   `Sistema`; `ALTER COLUMN ... SET NOT NULL`; FK composita e indice.
6. `DROP CONSTRAINT "CK_Attrezzature_UnitaOraria"`, `DROP COLUMN "UnitaMisura"`.

`Down`: ricrea `Attrezzature."UnitaMisura" varchar(15)` valorizzata con la sigla, il check,
poi elimina FK, colonna `UnitaMisuraId` e tabella.

Verifica: test di integrazione che applica le migration fino alla precedente
(`Promemoria`), inserisce attrezzature con "sacco", "Sacco ", "viaggio", "h", applica
`UnitaMisura` e controlla unità e collegamenti (spec `unita-misura` › Unità delle attrezzature
esistenti).

### D6. Import Excel

- Nuovo `TracciatoUnitaMisura` (`Nome = "unita-misura"`, foglio "Unità di misura"): colonne
  Sigla* e Descrizione; `UnitaMisuraValidator`; chiave `lower(trim(sigla))` tra le attive;
  creazione con Ordine in coda, `Sistema = false`. Registrato in `MapImportazioni`.
- Tendine dinamiche: `ColonnaModello` riceve `Suggerimenti` (lista scritta sul foglio
  "Elenchi" con convalida `ErrorStyle = Warning`, come le scelte, ma **senza** controllo
  stretto in `LettoreExcel`: il valore resta testo). `IModello` aggiunge
  `Task PreparaAsync(RapportiniDbContext db, CancellationToken ct)` (default vuoto) e le colonne
  diventano calcolabili dopo la preparazione. Il motore chiama `PreparaAsync` prima di
  generare il modello, dell'anteprima e della conferma (l'endpoint `modello` diventa async e
  riceve il DbContext).
- `TracciatoAttrezzature.PreparaAsync` carica le unità attive non di sistema
  (`Dictionary<string chiave, (int Id, string Sigla)>`); `Costruisci` risolve la sigla:
  Unitario senza sigla → errore esistente; sigla non trovata → `Motivo` "Unità di misura
  sconosciuta: {valore}". `DatiAttrezzatura` porta `UnitaMisuraId` e la sigla canonica
  (per `Descrizione` e anteprima). In conferma la rivalidazione ricarica le unità: un'unità
  disattivata nel frattempo produce il 400 "riga N" già previsto dal motore.
- Il tracciato deve quindi essere istanziato per richiesta (oggi le istanze sono create una
  volta in `MapImportazioni`): si passa a una factory `() => new TracciatoX()` per richiesta,
  così lo stato di `PreparaAsync` non è condiviso tra aziende.

### D7. Frontend

- `core/modelli.ts`: `UnitaMisura { id, sigla, descrizione, ordine, sistema, attivo }`,
  `UnitaMisuraInput`; `Attrezzatura` aggiunge `unitaMisuraId`; `AttrezzaturaInput` usa
  `unitaMisuraId` al posto di `unitaMisura`.
- `core/anagrafiche.service.ts`: `unitaMisura()`, `salvaUnitaMisura()`; `Elenco` e `riordina`
  accettano `'unita-misura'`.
- `anagrafiche.page.ts`: segmento `unita` ("Unità") con elenco riordinabile, sigla +
  descrizione, badge "sistema" sulle ore (riga non apribile); "Importa da Excel" mappa
  `unita` → `unita-misura`; le unità si caricano con le altre anagrafiche e si passano a
  `ModaleAttrezzatura` via `componentProps`.
- `modali.ts`: nuovo `ModaleUnitaMisura` (sigla, descrizione, attiva, elimina);
  `ModaleAttrezzatura` sostituisce l'`ion-input` con `ion-select` (`data-testid="campo-unita"`)
  sulle unità attive non di sistema, più l'unità attuale se disattivata; etichetta del costo
  `€/{sigla}`.
- `importazioni.service.ts`: `Anagrafica` e `ANAGRAFICHE` includono `'unita-misura'`.
- Nessuna modifica a `intervento.page.ts`, `oggi.page.ts`, `mese-interventi.page.ts`,
  `coda.service.ts`: continuano a leggere `unitaMisura` (sigla).

## Risks / Trade-offs

- [Rinominare un'unità cambia la sigla mostrata anche nei mesi chiusi] → accettato: è lo stesso
  comportamento di oggi per il nome dell'attrezzatura; quantità e importi restano storicizzati.
  Il modale unità avvisa "La sigla cambia anche nei rapportini già registrati".
- [Attrezzature Unitarie esistenti con unità "h"] → collegate all'unità di sistema; alla prima
  modifica l'Amministratore riceve 400 e sceglie "A ore" o un'altra unità. Test in migration.
- [Client vecchi (PWA in cache) che inviano `unitaMisura` testuale] → l'endpoint admin risponde
  400 su `unitaMisuraId` per le Unitarie; impatto solo sull'Amministratore, risolto dal reload
  dell'app. Le letture degli Operatori non cambiano formato.
- [Tracciati di import condivisi tra richieste] → factory per richiesta (D6).

## Migration Plan

1. Merge e archiviazione di `add-excel-import`; branch `add-units` da `main`.
2. Deploy normale: la migration `UnitaMisura` gira all'avvio come le precedenti; frontend e
   backend nello stesso rilascio.
3. Rollback: `dotnet ef database update Promemoria` (Down ricrea la colonna di testo dalle
   sigle) e redeploy della versione precedente.
