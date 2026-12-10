# Design

## Context

- Motivazioni in `proposal.md`; requisiti in `specs/import-excel/spec.md`.
- Riferimento funzionale: `gestione-casa` (`Casa.Api/Importazioni/`: `GeneratoreModello`,
  `LettoreModello`, `ValidatoreRighe`, `ImportazioneEndpoints`; frontend
  `movimenti/importazione/`). Qui lo schema è lo stesso ma generalizzato a cinque anagrafiche.
- Le anagrafiche esistono già con i loro endpoint e validatori in
  `Rapportini.Api/Funzionalita/`:
  - `Anagrafiche.cs`: `TipoAttivitaRequest`/`Validator` (Nome ≤ 60, TariffaOraria
    `Importo(10,2)`), `AttrezzaturaRequest`/`Validator` (Nome ≤ 80, TipoCosto, Costo
    `Importo(10,2)`, UnitaMisura ≤ 15 obbligatoria se Unitario), `MezzoRequest`/`Validator`
    (Nome ≤ 60, Targa normalizzata ≤ 10, CostoKm `Importo(6,3)`); unicità del nome **tra gli
    attivi** per tipi di attività e attrezzature (409), nessuna unicità per i mezzi; `Ordine`
    assegnato con `ProssimoOrdineAsync`.
  - `Clienti.cs`: `ClienteRequest`/`ClienteValidator` (P.IVA e CF con controllo, SDI, PEC,
    email...), `IndirizzoRequest`/`IndirizzoValidator` (CAP 5 cifre, provincia 2 lettere);
    nessuna unicità del nome; creazione con geocodifica sincrona per indirizzo
    (`CalcoloDistanzaService.CalcolaAsync`); ricalcolo a blocchi `POST /admin/distanze/ricalcola?blocco=n`
    (409 senza sede, 503 se il servizio non risponde).
  - `Dipendenti.cs`: `DipendenteRequest`/`Validator`; email minuscola, `UNIQUE (AziendaId, Email)`
    anche tra i disattivati; `CollegaAsync` collega l'`Utente` con la stessa email;
    `CacheAccessi.InvalidaAzienda` dopo la creazione.
- Le tabelle non cambiano: nessuna migration. Entità toccate in scrittura (solo INSERT):
  `TipiAttivita`, `Attrezzature`, `Mezzi`, `Clienti`, `IndirizziClienti`, `Dipendenti`; tutte
  `IDiAzienda`, `AziendaId` valorizzato dal `SaveChanges` del DbContext.
- ClosedXML 0.105 è già referenziato da `Rapportini.Api`.

## Goals / Non-Goals

**Goals:**
- Stesse regole dell'app senza duplicarle: si riusano i validatori FluentValidation esistenti.
- Un unico motore (lettura file, stati, conferma) e un "tracciato" piccolo per anagrafica.
- Nessuno stato lato server tra anteprima e conferma.

**Non-Goals:**
- Aggiornamento di elementi esistenti (decisione utente: gli esistenti si saltano).
- Un unico file con tutte le anagrafiche; esportazione delle anagrafiche esistenti.
- Import di canoni, assenze, interventi; formati diversi da `.xlsx`.
- Geocodifica durante la conferma.

## Decisions

### D1. Tracciato per anagrafica + motore comune
`Funzionalita/Importazioni/`:
- `ModelloExcel` (generatore) e `LettoreExcel` (lettura celle) generici, guidati da una
  descrizione delle colonne: `ColonnaModello(Intestazione, Obbligatoria, Tipo: Testo|Numero|Scelta, Scelte?, Formato?)`.
- `ITracciato<TDati>` con: `Nome` (segmento di rotta), `NomeFile`, `Colonne`, `Istruzioni`,
  `Costruisci(righe lette) → elementi` (per i clienti raggruppa), `ValidaAsync(dati, contesto)`
  (validatore esistente + controlli di unicità), `ChiaveEsistente` e `CreaAsync(db, dati)`.
- Cinque implementazioni: `TracciatoClienti`, `TracciatoDipendenti`, `TracciatoTipiAttivita`,
  `TracciatoAttrezzature`, `TracciatoMezzi`. Ogni tracciato costruisce il `XxxRequest`
  esistente dai dati letti e lo passa al validatore esistente: i messaggi d'errore sono gli
  stessi dell'app.
Alternativa: cinque copie del codice di gestione-casa → regole e limiti divergerebbero.

### D2. Endpoint
Gruppo `admin.MapGroup("/importazioni")` (policy Amministratore → 403 Operatore; filtro
membro → 404), mappato con un metodo generico per tracciato:

| Metodo | Path (`/api/v1/aziende/{aziendaId}/admin/importazioni/...`) | Request | Response |
|---|---|---|---|
| GET | `{anagrafica}/modello` | — | 200 `.xlsx`, `Content-Disposition: modello-{anagrafica}.xlsx` |
| POST | `{anagrafica}/anteprima` | multipart `file` | 200 `AnteprimaDto<TDati>`; 400 file non valido |
| POST | `{anagrafica}/conferma` | `{ elementi: TDati[] }` | 200 `{ creati }`; 400 errori per riga |

`{anagrafica}` ∈ `clienti`, `dipendenti`, `tipi-attivita`, `attrezzature`, `mezzi` (rotte
letterali, quindi altri valori → 404). Anteprima: `DisableAntiforgery`,
`RequestSizeLimit(1 MB + 64 KB)` → 413 oltre.

```
AnteprimaDto<T> {
  elementi: [ { righe: int[], stato: "Valido"|"Errore"|"GiaPresente",
                errori: string[],          // "Riga 5: <motivo>"
                descrizione: string,       // es. "Rossi Mario · mario@x.it"
                dati: T | null } ],         // null se Errore
  valide: int, errori: int, giaPresenti: int }
```
`TDati` (camelCase, senza Id né importi calcolati):
- `DatiTipoAttivita { riga, nome, tariffaOraria? }`
- `DatiAttrezzatura { riga, nome, tipoCosto, costo, unitaMisura? }`
- `DatiMezzo { riga, nome, targa?, costoKm? }`
- `DatiDipendente { riga, nome, cognome, email, ruolo, registraOre, costoOrario?, costoInternoOrario? }`
- `DatiCliente { righe[], tipo, nome, partitaIva?, codiceFiscale?, codiceSdi?, pec?, email?,
  telefono?, note?, addebitaTrasferta, indirizzi: [{ riga, etichetta?, via, cap, comune, provincia, noteAccesso? }] }`

La conferma accetta al massimo 500 elementi (`ConfermaValidator`), non accetta Id: i dati non
contengono riferimenti ad altre entità, quindi non esiste un caso di riferimento cross-azienda.

### D3. Colonne dei modelli (* obbligatoria nell'intestazione)

| Anagrafica | Colonne | Tendine |
|---|---|---|
| tipi-attivita | Nome*, Tariffa oraria | — |
| attrezzature | Nome*, Tipo costo*, Costo*, Unità di misura | Tipo costo: Orario, Unitario |
| mezzi | Nome*, Targa, Costo al km | — |
| dipendenti | Nome*, Cognome*, Email*, Ruolo, Registra ore, Costo orario, Costo interno orario | Ruolo; Registra ore: Sì, No |
| clienti | Nome*, Tipo, Partita IVA, Codice fiscale, Codice SDI, PEC, Email, Telefono, Addebita trasferta, Note, Etichetta indirizzo, Via*, CAP*, Comune*, Provincia*, Note accesso | Tipo; Addebita trasferta: Sì, No |

Predefiniti per celle vuote: Ruolo Operatore, Registra ore Sì, Tipo cliente Privato, Addebita
trasferta Sì. Formati: valuta `#,##0.00` (costo al km `#,##0.000`), CAP e Partita IVA come
testo (`@`) per non perdere gli zeri iniziali. Le tendine stanno in un foglio "Elenchi" nascosto
con `ErrorStyle = Warning` (la validazione vera è del server). Foglio dati = nome
dell'anagrafica ("Clienti", "Mezzi"...), 100 righe pre-formattate; foglio "Istruzioni".
Generati al volo (niente file statici): i valori fissi vengono dagli enum C#.

### D4. Lettura delle celle (come gestione-casa D4)
- Colonne per intestazione normalizzata (trim, minuscole, senza accenti), ordine libero;
  obbligatorie mancanti → 400 "Colonne mancanti: …". Si legge il foglio col nome
  dell'anagrafica o, in mancanza, il primo.
- Numeri: cella numerica (passando da `ToString("R")` per evitare il rumore del double) o testo
  `1.234,50`/`1234.50` (stessa `InterpretaNumero` di gestione-casa). Nessun arrotondamento:
  decimali in eccesso → errore dal validatore `Importo(p, s)`.
- Testi: valore formattato, trim, vuoto → null; celle con errore Excel → errore di riga. CAP o
  P.IVA numerici (zeri iniziali persi) sono riportati a 5/11 cifre con zeri a sinistra.
- Scelte: confronto case-insensitive su nome enum o etichetta ("Sì"/"Si"/"No").
- Limiti: `.xlsx` per estensione e apertura ClosedXML, ≤ 1 MB, ≤ 500 righe dati (fino
  all'ultima riga non vuota), righe completamente vuote ignorate. Tutto in `MemoryStream`.

### D5. Stati, chiavi e duplicati
Per ogni elemento: errori di lettura + validatore → Errore; altrimenti si confronta la chiave
con gli esistenti (una query per richiesta, filtro azienda globale) → GiaPresente; altrimenti
Valido. Chiavi (normalizzate con trim e minuscole; per i nomi dei clienti anche senza accenti
come `ClientiEndpoints.Normalizza`):

| Anagrafica | Esistenti confrontati | Chiave |
|---|---|---|
| tipi-attivita, attrezzature | attivi | nome |
| mezzi | attivi | targa normalizzata se presente, altrimenti nome |
| dipendenti | tutti | email |
| clienti | tutti | P.IVA, oppure CF, oppure nome (corrispondenza su una qualsiasi) |

Nello stesso file una chiave ripetuta rende Errore la seconda occorrenza ("Ripetuto alla riga
N"); per i clienti la ripetizione del nome è invece il raggruppamento (D6). La scelta di
confrontare tipi/attrezzature solo con gli attivi rispecchia la regola 409 dell'app; per
dipendenti è imposta dall'indice unico; per i clienti si includono i disattivati per non
ricreare clienti archiviati.

### D6. Raggruppamento clienti
Le righe lette si raggruppano per nome normalizzato nell'ordine di prima comparsa. I campi del
cliente si prendono dalla prima riga; una riga successiva con un campo del cliente valorizzato
e diverso → Errore del cliente "Dati del cliente diversi dalla riga N" (le celle vuote sono
ammesse). Ogni riga deve avere l'indirizzo completo (`IndirizzoValidator`); il primo è
`Predefinito`. Errori di qualunque riga rendono Errore l'intero cliente.

### D7. Conferma
Ricarica gli esistenti, rivalida ogni elemento con lo stesso codice dell'anteprima (non si fida
del client), controlla i duplicati interni; errori → 400 `ValidationProblem` con chiavi
`"riga N"`. Altrimenti, in una transazione (`BeginTransactionAsync` + un solo `SaveChanges`):
- Tipi di attività / attrezzature: `Ordine` = max esistente + 1, +2... nell'ordine del file;
  `Attivo = true`; attrezzature `Orario` → `UnitaMisura = "h"`.
- Mezzi: targa con `MezzoValidator.NormalizzaTarga`.
- Dipendenti: email minuscola, `ModificatoDaId` = Amministratore corrente, `CollegaAsync`
  (estratto in un metodo `internal` riusabile), poi `CacheAccessi.InvalidaAzienda`.
  Violazione dell'indice unico per concorrenza → 400 "Email già usata" (cattura
  `DbUpdateException` unique violation), nulla salvato.
- Clienti: `DaVerificare = false`, `CreatoDaId`/`ModificatoDaId` = Amministratore corrente;
  indirizzi con `StatoDistanza = DaCalcolare`, senza coordinate: **nessuna chiamata al servizio
  geografico** nella conferma (500 indirizzi × geocodifica + routes allungherebbero la
  richiesta oltre i timeout e consumerebbero quota in un colpo).
Nessun importo viene calcolato: si salvano solo tariffe e costi di listino, già validati
(`numeric(10,2)`, costo km `Importo(6,3)` come oggi).

### D8. Frontend
- `core/importazioni.service.ts`: `scaricaModello(anagrafica)` (blob con token → `scaricaFile`
  di `core/file.ts`), `anteprima(anagrafica, file)` (FormData), `conferma(anagrafica, elementi)`.
- Pagina `pagine/anagrafiche/importazione.page.ts`, rotta `anagrafiche/importa/:anagrafica`
  con `soloAmministratore`; titolo "Importa {anagrafica}". Passi come gestione-casa: scarica
  modello → scegli file → anteprima (badge Valido/Errore/Già presente, motivi in rosso,
  checkbox sui Validi, preselezionati; Già presente non selezionabili) → "Importa" disabilitato
  con errori o selezione vuota, e durante la richiesta → esito "N {anagrafica} importati".
- Clienti: dopo l'esito, ciclo `ricalcolaDistanze(20)` finché `rimanenti = 0`, con barra di
  avanzamento; 409 (sede mancante) → nota con link a Impostazioni; 503 → nota "riprova dalle
  Impostazioni".
- Scheda Anagrafiche: pulsante nella toolbar (icona `cloud-upload-outline`, "Importa da Excel")
  che naviga a `anagrafiche/importa/{segmento}`; al ritorno la lista si ricarica
  (`ionViewWillEnter` esistente).
- Offline: `ConnessioneService` esistente → avviso e azioni disabilitate.

## Risks / Trade-offs

- [Nomi clienti scritti in modo diverso ("Verdi srl" / "Verdi S.r.l.")] → la P.IVA/CF prevale
  sul nome; i casi residui si gestiscono con "Unisci" già esistente.
- [Excel trasforma CAP e P.IVA in numeri] → colonne formattate come testo nel modello e
  ripristino degli zeri iniziali in lettura.
- [Tendine poco supportate su Excel mobile/LibreOffice] → solo comodità; vale la validazione server.
- [Molti indirizzi da geocodificare] → calcolo a blocchi dopo la conferma con l'endpoint
  esistente; la quota giornaliera della console resta il limite, gli indirizzi non calcolati
  restano DaCalcolare e si riprendono dalle Impostazioni.
- [Import di amministratori per errore] → il Ruolo predefinito è Operatore e l'anteprima mostra
  il ruolo di ogni riga.
- [Dati personali nel file] → solo in memoria, nessun log dei valori.
- [Doppio tocco su Importa] → pulsante disabilitato durante la richiesta; alla seconda
  anteprima gli elementi risultano Già presenti.

## Migration Plan

1. Nessuna migration. Deploy backend (Cloud Run), poi PWA (Firebase Hosting).
2. Rollback: revisione precedente; gli elementi importati restano come normali anagrafiche.
