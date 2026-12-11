# Design

## Context

Vedi proposal.md (Why) e le delta spec `lista-lavori`, `simulazione-pianificazione`,
`pianificazione-lavori` per i requisiti. Stato attuale rilevante:

- `LavoroPianificato` (Data, OraInizio?, ClienteId, IndirizzoClienteId, Note, Stato, Sequenza) con
  `AssegnazioneLavoro` (DipendenteId, InterventoId?) e `AttivitaPrevista` (TipoAttivitaId, Minuti?,
  Descrizione, Ordine). Creazione/modifica in `Funzionalita/LavoriPianificati.cs` con
  `LavoroPianificatoRequest`.
- L'occupazione si calcola in `OccupazioneLavori.CalcolaAsync` (Api) sopra la funzione pura
  `Rapportini.Domain/Calcolo/CalcoloOccupazione.cs`: capienza = `Dipendente.OreGiornata` − assenze;
  lavoro senza durate = giornata intera → tutta la capienza residua, con ora → 1 h, entrambi "stima".
- `IndirizzoCliente` ha `Latitudine`/`Longitudine` (decimal?, valorizzate dalla geocodifica al
  salvataggio) e `DistanzaKm` dalla sede; `Azienda` ha `SedeLatitudine`/`SedeLongitudine`.
- Disattivazione invece di cancellazione: `IVerificaUtilizzo.InUsoAsync(TipoAnagrafica, id)`
  implementata da `Persistenza/VerificaUtilizzoInterventi.cs`, usata da Clienti e Anagrafiche.
- `Azienda.ArrotondamentoMinuti` (default 15) è il passo delle durate.
- Frontend: `pagine/pianificazione/pianificazione.page.ts` con selettore "Settimana | Mese", griglia
  dipendenti × giorni (largo) ed elenco per giorno (telefono), modale `lavoro-pianificato.modal.ts`,
  `indicatore-occupazione.component.ts`; funzioni pure in `core/pianificazione.service.ts`.

## Goals / Non-Goals

**Goals:**
- Algoritmo di simulazione puro, deterministico e testabile senza database (input → proposta).
- Un'unica definizione di capienza: la simulazione parte dall'occupazione già calcolata dal backend.
- Nessuna nuova chiamata al servizio geografico, nessuna nuova dipendenza (niente solver esterni).

**Non-Goals:**
- Ottimo globale (VRP/scheduling esatto): basta un'euristica comprensibile e stabile.
- Tempi di spostamento sottratti alla capienza e orari reali di percorrenza.
- Vincoli di squadra (voce che richiede due persone insieme), competenze, mezzi o attrezzature.
- Ripianificazione automatica dei lavori già esistenti: la simulazione aggiunge, non sposta.
- Sabato e domenica, festività: la simulazione usa solo lunedì–venerdì.
- Salvataggio delle simulazioni o storico delle proposte.
- Lista lavori per l'Operatore.

## Decisions

### D1. Entità `LavoroDaFare` (tabella `LavoriDaFare`)

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int | PK, IDENTITY |
| AziendaId | int | NOT NULL, FK → Aziende |
| TipoAttivitaId | int | NOT NULL, FK composita (AziendaId, TipoAttivitaId) → TipiAttivita |
| Descrizione | varchar(200) | NOT NULL |
| ClienteId | int | NOT NULL, FK composita → Clienti |
| IndirizzoClienteId | int | NOT NULL, FK composita → IndirizziClienti |
| DipendentePreferitoId | int | NULL, FK composita → Dipendenti |
| StimaMinuti | int | NOT NULL, CHECK > 0 |
| NonPrimaDel | date | NULL |
| EntroIl | date | NULL, CHECK `EntroIl IS NULL OR NonPrimaDel IS NULL OR EntroIl >= NonPrimaDel` |
| Note | varchar(1000) | NULL |
| Chiuso | boolean | NOT NULL DEFAULT false |
| ChiusoIl | timestamptz | NULL |
| CreatoIl, ModificatoIl | timestamptz | NOT NULL |
| CreatoDaId, ModificatoDaId | int | NOT NULL, → Dipendenti |

- Indici: `(AziendaId, Chiuso, EntroIl)` per la lista e la simulazione; UNIQUE `(AziendaId, Id)` come
  target delle FK composite.
- Implementa `IDiAzienda` e `IConAudit` (global query filter e audit come le altre entità).
- Lo stato (Da pianificare / In parte / Pianificato / Chiuso) **non si salva**: si deriva da `Chiuso`
  e dall'avanzamento, come `StatoAssegnazione`. Salvare solo `Chiuso` evita di dover tenere allineato
  uno stato a ogni modifica/annullamento dei lavori collegati. Alternativa scartata: enum
  `StatoLavoroDaFare` salvato e aggiornato da trigger applicativi in tre endpoint diversi.
- `TipoAttivitaId` obbligatorio: serve a generare l'attività prevista del lavoro pianificato, e quindi
  a precompilare l'intervento con "Registra". "Lavoro da fare" = tipo di attività + descrizione libera.

Nuova colonna su `LavoriPianificati`: `LavoroDaFareId int NULL`, FK composita `(AziendaId,
LavoroDaFareId)` → `LavoriDaFare(AziendaId, Id)` ON DELETE RESTRICT, indice `(AziendaId, LavoroDaFareId)`.

Migration `AddListaLavori`: crea tabella, check, indici, FK e la colonna nullable; `Down` le toglie.

### D2. Avanzamento

`MinutiPianificati(voce) = Σ_lavori collegati non annullati ( Σ_attività Minuti ?? 0 ) × n°assegnati`;
`MinutiResidui = max(0, StimaMinuti − MinutiPianificati)`; `MinutiOltre = max(0, MinutiPianificati −
StimaMinuti)`; `Stima = true` se almeno un lavoro collegato non ha durate. Calcolato in una query
aggregata (GROUP BY LavoroDaFareId) riusata da elenco, dettaglio, validazione e simulazione.

Il lavoro senza durate non conta ore sulla voce (a differenza dell'occupazione, dove vale la giornata):
la voce misura ore-persona dichiarate, una giornata "a stima" non è una misura.

### D3. Endpoint lista lavori

Gruppo `/api/v1/aziende/{aziendaId}/admin/lista-lavori` (policy Amministratore):

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | `/?stato=aperte\|chiuse\|tutte&clienteId&dipendenteId` | — | `LavoroDaFareDto[]` |
| GET | `/{id}` | — | `LavoroDaFareDto` |
| POST | `/` | `LavoroDaFareRequest` | 201 `LavoroDaFareDto` |
| PUT | `/{id}` | `LavoroDaFareRequest` | `LavoroDaFareDto` |
| POST | `/{id}/chiudi` | — | `LavoroDaFareDto` |
| POST | `/{id}/riapri` | — | `LavoroDaFareDto` |
| DELETE | `/{id}` | — | 204, 409 se ha lavori collegati (anche annullati) |

```
LavoroDaFareRequest(int TipoAttivitaId, string Descrizione, int ClienteId, int IndirizzoClienteId,
    int? DipendentePreferitoId, int StimaMinuti, DateOnly? NonPrimaDel, DateOnly? EntroIl, string? Note)
LavoroDaFareDto(int Id, int TipoAttivitaId, string TipoAttivitaNome, string Descrizione, int ClienteId,
    string ClienteNome, int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta,
    int? DipendentePreferitoId, string? DipendentePreferitoNome, int StimaMinuti, DateOnly? NonPrimaDel,
    DateOnly? EntroIl, string? Note, StatoLavoroDaFare Stato, int MinutiPianificati, int MinutiResidui,
    int MinutiOltre, bool Stima, bool Scaduta)
```

`StatoLavoroDaFare` è un enum di sola lettura nel DTO (DaPianificare, InParte, Pianificato, Chiuso).
In modifica il cliente non si cambia se la voce ha lavori collegati (→ 400 su `clienteId`).
`Scaduta = !Chiuso && MinutiResidui > 0 && EntroIl < oggi`. Ordinamento: `EntroIl` nulls last, poi
`Id`. Validatore FluentValidation: stima > 0 e multipla di `ArrotondamentoMinuti`, date coerenti,
indirizzo del cliente, preferito attivo con `RegistraOre`, riferimenti dell'azienda (→ 400).

`LavoroPianificatoRequest` riceve in coda `int? LavoroDaFareId = null` (retrocompatibile);
`LavoroPianificatoDto` aggiunge `int? LavoroDaFareId, string? LavoroDaFareDescrizione`. Validazione:
voce esistente nell'azienda, non chiusa, stesso `ClienteId` (→ 400). In modifica, una voce chiusa già
collegata resta accettata (si può spostare un lavoro di una voce chiusa senza staccarlo). La duplica
copia il collegamento.

`VerificaUtilizzoInterventi.InUsoAsync` aggiunge le `LavoriDaFare` per Cliente, IndirizzoCliente,
TipoAttivita e Dipendente.

### D4. Endpoint simulazione

Nel gruppo `/admin/lavori-pianificati`:

| Metodo | Path | Request | Response |
|---|---|---|---|
| POST | `/simulazione` | `SimulazioneRequest(DateOnly Lunedi, TimeOnly? OraInizio)` | `SimulazioneDto` |
| POST | `/simulazione/conferma` | `ConfermaSimulazioneRequest(List<PropostaRequest> Proposte)` | 201 `LavoroPianificatoDto[]` |

```
SimulazioneDto(DateOnly Dal, DateOnly Al, List<PropostaDto> Proposte, List<NonCollocataDto> NonCollocate,
    OccupazioneDto Occupazione)        // occupazione con le proposte già incluse
PropostaDto(int LavoroDaFareId, string Descrizione, int ClienteId, string ClienteNome, string Indirizzo,
    DateOnly Data, TimeOnly OraInizio, int DipendenteId, int Minuti, short Ordine,
    List<SegnalazioneProposta> Segnalazioni)   // Scaduta, NonAlPreferito, PosizioneSconosciuta
NonCollocataDto(int LavoroDaFareId, string Descrizione, int MinutiNonCollocati, MotivoNonCollocata Motivo)
    // InizioDopoLaSettimana, CapienzaInsufficienteEntroScadenza, CapienzaInsufficiente,
    // AnagraficaDisattivata, ResiduoSottoIlPasso
PropostaRequest(int LavoroDaFareId, DateOnly Data, TimeOnly OraInizio, int DipendenteId, int Minuti)
```

- `Lunedi` deve essere un lunedì (400). I giorni considerati sono `max(Lunedi, oggi) .. Lunedi+4`; se
  vuoto → 400. `OraInizio` default 08:00.
- POST e non GET per la simulazione: calcolo potenzialmente non banale e parametri che cresceranno;
  non è idempotente rispetto al tempo (dipende da "oggi") ma non modifica nulla.
- **Conferma senza stato lato server**: il client rimanda le proposte incluse. Il backend le
  rivalida (voce dell'azienda e aperta, cliente/indirizzo dalla voce, dipendente attivo con
  RegistraOre, data nei limiti della voce e nel lunedì–venerdì, minuti > 0 e multipli del passo,
  Σ minuti per voce ≤ residuo attuale) in una transazione: tutto o niente. Residuo insufficiente o voce
  chiusa, o cliente/indirizzo/attività disattivati → 409
  `"La lista lavori è cambiata: rilancia la simulazione"`; il resto → 400. La capienza
  **non** si ricontrolla: la proposta è un consiglio e la pianificazione manuale già ammette
  l'overbooking (lo mostra come "Oltre").
- Ogni proposta diventa un `LavoroPianificato` (Stato Pianificato, OraInizio, cliente/indirizzo/note
  della voce, `LavoroDaFareId`, un'assegnazione, una `AttivitaPrevista` con TipoAttivitaId e
  Descrizione della voce e `Minuti` proposti). Nessun merge in lavori di squadra.
- Alternativa scartata: salvare la simulazione (tabella bozze) e confermarla per id. Più robusta contro
  la manomissione ma aggiunge tabella, pulizia e stato; la rivalidazione completa copre lo stesso rischio.

### D5. Algoritmo (`Rapportini.Domain/Pianificazione/SimulatorePianificazione.cs`)

Funzione pura `Simula(InputSimulazione) → RisultatoSimulazione`. L'endpoint carica: voci aperte con
residuo > 0 (con coordinate dell'indirizzo), dipendenti attivi con RegistraOre, capienza residua per
dipendente×giorno da `OccupazioneLavori` (capienza − pianificati, minimo 0), ultima ora di fine dei
lavori con ora di ogni dipendente×giorno, coordinate della sede, passo, oggi.

1. **Urgenza**: ordina le voci per (`EntroIl` nulls last, `NonPrimaDel` nulls first, residuo
   decrescente, Id). Le scadute (`EntroIl < oggi`) hanno finestra effettiva = tutti i giorni.
   Voci con `NonPrimaDel` > venerdì → non collocate `InizioDopoLaSettimana`.
2. **Collocazione greedy** voce per voce, in ordine di urgenza. Per la voce corrente si scelgono i
   candidati (dipendente, giorno) ammessi dalla finestra con capienza ≥ blocco minimo
   (`min(60, residuo)` arrotondato al passo), ordinati per:
   1. preferito prima degli altri;
   2. **continuità**: stesso dipendente e giorno consecutivo a un blocco già assegnato alla voce;
   3. **zona**: distanza (haversine) tra l'indirizzo della voce e il baricentro degli indirizzi già
      proposti al dipendente quel giorno; giornata vuota = soglia fissa di 10 km (così si riempie una
      giornata già "in zona" e se ne apre una nuova quando le altre sono più lontane). La distanza dalla
      sede non entra nel confronto: è uguale per tutte le giornate vuote e, con la sede in una delle due
      zone, farebbe mescolare le zone. Voce senza coordinate: stesso costo per tutti i candidati;
   4. giorno più vicino; 5. Id dipendente (determinismo).
   Si assegna `min(residuo, capienza residua)` arrotondato per difetto al passo, si scala la capienza e
   si ripete finché la voce non è esaurita o non ci sono candidati. Il residuo rimasto → non collocata
   (`CapienzaInsufficienteEntroScadenza` se la voce ha `EntroIl` nella settimana, altrimenti
   `CapienzaInsufficiente`).
   Un residuo minore del passo (passo aumentato dopo la creazione) → `ResiduoSottoIlPasso`. Le voci con
   anagrafiche disattivate non entrano nell'algoritmo: l'endpoint le elenca come `AnagraficaDisattivata`.
3. **Giro**: per ogni dipendente×giorno si ordinano le proposte con nearest-neighbour dalla sede
   (voci senza coordinate in coda, segnalate `PosizioneSconosciuta`); `OraInizio` della prima =
   max(ora di inizio richiesta, fine dell'ultimo lavoro con ora già pianificato), le successive
   iniziano alla fine della precedente. Nessun tempo di viaggio.
4. Segnalazioni: `NonAlPreferito` se la voce ha un preferito diverso dal dipendente proposto,
   `Scaduta` se `EntroIl < oggi`.

Distanza haversine su `double` (raggio 6371 km), sufficiente per confrontare clienti nel raggio di
qualche decina di km; nessun uso di `DistanzaKm` (è dalla sede, non tra clienti). Complessità
O(voci × dipendenti × giorni × blocchi): con 5 dipendenti, 5 giorni e decine di voci è istantaneo.

Alternative scartate: clustering preliminare k-means per zona (instabile, parametro k da scegliere);
solver di ottimizzazione (OR-Tools): dipendenza pesante per 5 dipendenti; Routes API per i tempi reali
(consumo di quota a pagamento, scelta dell'utente).

### D6. Frontend

- **Lista lavori**: terzo valore del selettore della schermata Pianificazione ("Settimana | Mese |
  Lista"), memorizzato come gli altri. Elenco con filtro stato (Aperte default, Chiuse, Tutte), cliente,
  preferito; ogni voce mostra stato, "pianificate / stima" con barra (riuso dell'indicatore di
  occupazione), scadenza e badge "Scaduta". Modale `lavoro-da-fare.modal.ts` (creazione/modifica,
  Chiudi/Riapri/Elimina); la stima si inserisce in ore con step pari al passo.
- **Modale lavoro pianificato**: select facoltativa "Dalla lista lavori" con le voci aperte del cliente
  scelto; scegliendola precompila attività prevista e note se vuote.
- **Simulazione**: pulsante "Simula settimana" nella toolbar della vista settimanale. Lo stato
  dell'anteprima è un signal della pagina (`anteprima: SimulazioneDto | null`, `esclusi: Set<number>`
  per indice): griglia ed elenco mostrano le proposte con stile tratteggiato e etichetta "Proposta",
  un toggle per escluderle; l'occupazione mostrata in anteprima si ricalcola sul client togliendo i
  minuti delle escluse dall'`Occupazione` ricevuta (funzione pura in `pianificazione.service.ts`).
  Una barra in fondo mostra "N proposte · X h", le non collocate (espandibili con motivo) e i pulsanti
  "Scarta" e "Conferma". Cambio settimana o filtri chiudono l'anteprima (con conferma se ci sono
  proposte). 409 alla conferma → avviso e pulsante "Rilancia simulazione".

## Risks / Trade-offs

- [Greedy non ottimo: una voce urgente può "rubare" il preferito a una meno urgente] → ordine di
  urgenza esplicito e documentato; l'anteprima permette di escludere e poi sistemare a mano.
- [Indirizzi senza coordinate (geocodifica fallita)] → proposti senza criterio di zona e segnalati;
  la correzione dell'indirizzo li sistema alle simulazioni successive.
- [Linea d'aria ≠ strada (fiumi, colline)] → è solo un criterio di raggruppamento, non un costo;
  accettabile per una zona di lavoro locale.
- [Proposte rimandate dal client manomesse] → rivalidazione completa alla conferma (D4).
- [Nessun tempo di viaggio: le ore di inizio proposte sono ottimistiche] → l'ora è un'indicazione,
  modificabile; un margine di spostamento configurabile può arrivare in un change successivo.
- [Due amministratori che confermano simulazioni sovrapposte] → il controllo sul residuo in
  transazione impedisce di superare la stima; la capienza può andare "Oltre", visibile nella griglia.

## Migration Plan

1. Migration `AddListaLavori` (solo aggiunte, colonna nullable): nessun backfill, deploy senza fermo.
2. Deploy backend prima del frontend (il campo `lavoroDaFareId` è facoltativo, i client vecchi
   continuano a funzionare).
3. Rollback: frontend precedente + `Down` della migration (perde le voci della lista e i collegamenti,
   i lavori pianificati restano).
