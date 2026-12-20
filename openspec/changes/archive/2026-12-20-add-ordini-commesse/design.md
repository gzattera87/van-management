## Context

`PreventiviAzioni.AccettaAsync` porta il preventivo ad Accettato e il potenziale a cliente, senza
altro effetto. Le righe conservano costo e prezzo copiati e, per gli assiemi, `DistintaBaseId`.

## Goals / Non-Goals

**Goals**: budget ricostruibile voce per voce; varianti senza un secondo editor; Operatori al lavoro
senza vedere importi.

**Non-Goals**: ore, prelievi, fatture, calendario (change successive); firma del cliente; commesse su
veicoli dell'azienda.

## Decisions

### D1. L'ordine non è un'entità
La conferma d'ordine è un documento della commessa, non una tabella: preventivo accettato, ordine e
commessa sarebbero sempre uno a uno. Alternativa scartata: entità `Ordine`, che obbligherebbe a
tenere allineate tre copie delle stesse righe.

### D2. Modello

`TipoDocumento` si estende con `Commessa = 2`.

`Commessa` (`IDiAzienda`, `IConAudit`, `IConAutore`)
| Colonna | Tipo | Note |
|---|---|---|
| Id, AziendaId | int | UNIQUE (AziendaId, Id) |
| Anno, Numero | smallint, int | UNIQUE (AziendaId, Anno, Numero), da `Numeratori` |
| Tipo | smallint | Allestimento 1, Intervento 2 |
| Stato | smallint | DaIniziare 1, InLavorazione 2, Sospesa 3, Completata 4, Consegnata 5, Annullata 6 |
| SoggettoId | int | FK composita; è il committente, non cambia col proprietario |
| VeicoloId | int | NULL finché DaIniziare |
| PreventivoId | int | NULL; UNIQUE WHERE Stato <> 6 |
| Titolo | varchar(200) | dall'oggetto del preventivo |
| ArrivoPrevisto, ConsegnaPrevista | date | NULL |
| ArrivatoIl, ConsegnatoIl | date | NULL |
| KmArrivo | int | NULL; aggiorna `Veicolo.Chilometri` se maggiore |
| NoteInterne, NoteOfficina | varchar(2000) | le seconde le vede l'Operatore |
| MotivoAnnullo | varchar(500) | |
| CostoPreventivato | numeric(12,2) | `Preventivo.CostoTotale`, più le varianti |
| RicavoPrevisto | numeric(12,2) | imponibile del preventivo, più le varianti |
| ChiaveConferma | varchar(200) | PDF in archivio |
| audit, xmin | | |

CHECK: Tipo = 1 ⇒ PreventivoId valorizzato.

`VoceBudget` (figlia, sola lettura dopo la creazione)
| Colonna | Tipo | Note |
|---|---|---|
| Id, CommessaId | int | |
| PreventivoId | int | preventivo o variante da cui nasce |
| Tipo | smallint | Materiale 1, Manodopera 2, Altro 3 |
| ArticoloId, TipoLavorazioneId | int | NULL |
| Descrizione, UnitaMisura | varchar(2000), varchar(15) | copiate |
| Quantita | numeric(12,3) | può essere negativa per una variante |
| Minuti | int | solo Manodopera |
| CostoUnitario | numeric(12,4) | NULL = sconosciuto |
| Costo | numeric(12,2) | NULL se manca il costo unitario |

`FaseCommessa`: Id, CommessaId, TipoLavorazioneId, Descrizione varchar(200), MinutiPrevisti int,
Ordine smallint, Stato (DaFare 1, InCorso 2, Fatta 3), FattaIl, FattaDaId, audit. Le fasi sono operative e si
modificano; il budget no.

`RataCommessa`: Id, CommessaId, Descrizione varchar(100), Percentuale numeric(5,2) NULL, Importo
numeric(12,2) (imponibile), Evento (Conferma 1, Arrivo 2, Data 3), DataPrevista NULL, Ordine. Si
salvano solo gli acconti: il saldo è sempre `RicavoPrevisto − Σ acconti`.

`FotoCommessa` (`IDiAzienda`): Id, AziendaId, CommessaId, FaseId NULL, Momento (Arrivo 1, Lavorazione 2,
Consegna 3, Danno 4), Didascalia varchar(200), ChiaveFile, ChiaveMiniatura, Byte int, ScattataIl, autore.

`Preventivo.CommessaId int NULL`: valorizzato, il preventivo è una variante di quella commessa.

### D3. Esplosione del budget (`EsplosoreBudget`, puro, in Domain)
Per ogni riga delle sezioni che contano:

| Riga | Voci |
|---|---|
| Articolo Materiale | un Materiale |
| Articolo Servizio, riga Libera | un Altro |
| Articolo Assieme con `DistintaBaseId` | materiali e fasi della distinta × quantità, ricorsivo |
| Articolo Assieme senza distinta | un Altro |
| Manodopera | una Manodopera, `Minuti = arrotonda(Quantita × 60)` |
| Nota | niente |

- Quantità dei materiali con lo scarto, come `CalcolatoreDistinta`. Le sottodistinte usano la versione attiva.
- Materiali e fasi dei componenti prendono costi e costi orari standard correnti. Il loro totale
  può quindi differire da `CostoPreventivato`: la scheda mostra entrambi.
- Fasi: si raggruppano le voci Manodopera per (TipoLavorazione, Descrizione), sommando i minuti.

### D4. Stati
DaIniziare → InLavorazione ↔ Sospesa; InLavorazione → Completata → Consegnata. Completata può tornare
InLavorazione. Annullata da ogni stato tranne Consegnata, con motivo. InLavorazione richiede il veicolo.
Passare a Completata con fasi non Fatte chiede conferma. Da Consegnata si riapre solo l'Amministratore.

### D5. Varianti
Si riusano editor, calcoli e PDF del preventivo. Differenze quando `CommessaId` è valorizzato:
soggetto e veicolo sono quelli della commessa; `Quantita` può essere negativa, per togliere voci (si
adegua il CHECK di `RighePreventivo` e il validatore); il PDF si intitola "Variante alla commessa N/AAAA".
All'accettazione, nella stessa transazione: esplosione con segno, aggiunta alle voci di budget, somma di
`CostoPreventivato` e `RicavoPrevisto`, fasi nuove o minuti aggiornati (mai sotto 0). Commessa
Consegnata o Annullata → 409. Le varianti non aprono commesse.

### D6. Foto
Il client riduce a 1600 px e crea una miniatura da 320 px in JPEG, riusando la tecnica di
`ridimensiona-logo.ts`: la ricodifica elimina anche i dati EXIF, quindi la posizione. Il server accetta
JPEG e WebP fino a 2 MB, riconosciuti dal contenuto, e salva in `foto/{aziendaId}/{commessaId}/`.
Le immagini si leggono con URL firmati da 5 minuti.

### D7. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`.

| Metodo | Path | Note |
|---|---|---|
| GET, POST | /gestione/commesse | POST `{ preventivoId? , tipo, soggettoId?, veicoloId?, titolo?, arrivoPrevisto?, consegnaPrevista? }` |
| GET, PUT | /gestione/commesse/{id} | PUT dati generali, con `xmin` |
| POST | /gestione/commesse/{id}/stato | `{ stato, motivo?, confermaFasi? }` |
| PUT | /gestione/commesse/{id}/fasi | elenco intero |
| PUT | /gestione/commesse/{id}/acconti | elenco intero |
| POST, GET | /gestione/commesse/{id}/conferma-ordine | genera e archivia; scarica |
| POST | /gestione/commesse/{id}/varianti | crea il preventivo di variante |
| GET | /gestione/soggetti/{id}/commesse, /gestione/veicoli/{id}/commesse | |
| GET | /commesse, /commesse/{id} | tutti i ruoli: stati 1-4, DTO senza importi |
| POST | /commesse/{id}/fasi/{faseId}/stato | tutti i ruoli |
| GET, POST | /commesse/{id}/foto | tutti i ruoli, multipart |
| DELETE | /commesse/{id}/foto/{fotoId} | l'autore entro 24 ore, sempre da Gestione |

### D8. Piano degli acconti proposto
Si propone quello dell'ultima commessa di Allestimento, in percentuale. La prima volta nessun acconto:
tutto a saldo. Così non serve sapere ora se Mattia usi percentuali fisse.

## Risks / Trade-offs

- Distinte cambiate tra preventivo e apertura: le quantità vengono dalla versione salvata nella riga,
  i costi no. Lo scostamento è visibile e non altera il ricavo.
- 10 GB gratuiti di R2 si condividono con PDF e backup: le Impostazioni mostrano lo spazio delle foto.
