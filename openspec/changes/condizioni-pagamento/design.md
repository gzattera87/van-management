# Design

## Context

Motivazione in proposal.md. Stato del codice:

- `Azienda.GiorniPagamento` (0-365) è l'unico termine. `FattureEndpoints.ScadenzeDa` crea una scadenza a quei giorni, oppure usa quelle passate a `POST /fatture/{id}/emetti`.
  L'API accetta già più scadenze, ma la pagina della fattura non le invia mai.
- `Fattura.ModalitaPagamento` è un codice `varchar(4)`; il validatore ammette MP01, MP05, MP08, MP12. Le fatture da commessa e a consuntivo scrivono "MP05" fisso.
- `Preventivo.CondizioniPagamento` è testo libero (2000 caratteri), stampato nel PDF e mai usato dalla fattura.
- `GeneratoreFatturaPa` scrive già TP01 con più scadenze e TP02 con una. Il PDF stampa il codice grezzo ("MP05 · entro il ...").
- `LettoreFatturaPa` mette una scadenza alla data della fattura se il file non ha dati di pagamento, senza dire che l'ha inventata.
- `RataCommessa` dice **quando fatturare** (alla conferma, alla consegna). La condizione dice **quando si paga** una fattura. Restano due concetti separati.

## Goals / Non-Goals

**Goals**: un solo calcolo delle scadenze per fatture emesse e ricevute; accordo del preventivo rispettato fino alla fattura; nessun cambiamento ai documenti già emessi.

**Non-Goals**: rate con importo fisso; IVA tutta sulla prima rata; esclusione di agosto e dicembre; sconto cassa; file Ri.Ba. (CBI); più conti correnti dell'azienda;
unificazione di `MetodoPagamento` con le modalità; colonne nuove nell'importazione Excel dei soggetti.

## Decisions

### D1. Tabelle

`CondizioniPagamento` (`IDiAzienda`, audit, autore, `xmin`)
| Colonna | Tipo | Note |
|---|---|---|
| Id | int IDENTITY | PK; chiave alternativa (AziendaId, Id) |
| AziendaId | int | FK Aziende, RESTRICT |
| Nome | varchar(60) | UNIQUE (AziendaId, Nome), confronto senza maiuscole nell'API |
| Descrizione | varchar(200) NULL | testo per i documenti; se manca si usa il nome |
| Predefinita | bool | indice UNIQUE (AziendaId) WHERE "Predefinita" |
| Attivo | bool DEFAULT true | CHECK `NOT "Predefinita" OR "Attivo"` |

`RateCondizione` (riga figlia, senza AziendaId)
| Colonna | Tipo | Note |
|---|---|---|
| Id | int IDENTITY | PK |
| CondizioneId | int | FK CondizioniPagamento, CASCADE; indice |
| Percentuale | numeric(5,2) | CHECK > 0 e <= 100 |
| Giorni | smallint | CHECK 0-365 |
| FineMese | bool | |
| GiorniDopo | smallint DEFAULT 0 | CHECK 0-31; diverso da 0 solo con FineMese |
| Ordine | smallint | |

`ModalitaPagamento` (`IDiAzienda`, audit, autore, `xmin`): Id, AziendaId, Nome varchar(60) UNIQUE per azienda, Codice varchar(4) CHECK `~ '^MP(0[1-9]|1[0-9]|2[0-3])$'`,
Predefinita e Attivo con gli stessi vincoli. I codici con la loro descrizione stanno in `CodiciPagamento` (dominio), come `NatureIva`.

Colonne nuove, tutte con FK composita (AziendaId, XId), RESTRICT:
| Tabella | Colonne |
|---|---|
| Soggetti | CondizioneVenditaId, ModalitaVenditaId, CondizioneAcquistoId, ModalitaAcquistoId: int NULL |
| Preventivi | CondizionePagamentoId, ModalitaPagamentoId: int NULL; CondizioneDescrizione varchar(200) NULL, ModalitaNome varchar(60) NULL |
| Fatture | CondizionePagamentoId, ModalitaPagamentoId: int NULL; CondizioneDescrizione varchar(200) NULL, ModalitaNome varchar(60) NULL. `ModalitaPagamento` resta: è il codice copiato |

`Aziende.GiorniPagamento` e il suo CHECK si tolgono dopo la conversione.

*Alternativa scartata per le modalità*: elenco fisso di codici nel codice, come oggi. Non distingue "POS" da "PayPal", che hanno lo stesso codice.

### D2. Calcolo (`CalcolatoreScadenze`, dominio, puro)

```
data(rata) = fattura + Giorni                                             se non FineMese
           = fineMese(sposta(fattura, Giorni)) + GiorniDopo               se FineMese
sposta(d, g) = d + g/30 mesi   se g è multiplo di 30
             = d + g giorni    altrimenti

importo(i) = min(arrotonda(totale × percentuale(i) / 100), totale − Σ precedenti)     i < n
importo(n) = totale − Σ precedenti
```

Le rate con importo 0 si scartano. Con FineMese i multipli di 30 contano come mesi, secondo l'uso commerciale: una fattura del 31 gennaio "30 giorni fine mese" scade
il 28 febbraio, mentre sommando 30 giorni si arriverebbe al 2 marzo e quindi al 31 marzo. Senza FineMese si sommano i giorni di calendario, come oggi.

Esempio: 957,60 € al 15/03/2027, 50% a 30 FM e 50% a 60 FM → 478,80 € al 30/04/2027 e 478,80 € al 31/05/2027.

### D3. Da dove viene la proposta
La determina il server in un solo servizio, `PagamentoProposto`, separatamente per condizione e modalità:

```
fattura di commessa: preventivo accettato → cliente → predefinita
fattura libera, preventivo: cliente → predefinita
nota di credito: modalità della fattura d'origine; condizione nulla
fattura ricevuta: condizione di acquisto del fornitore → scadenza unica alla data
```

Un valore disattivato si salta se viene dal soggetto, ma resta valido se viene dal preventivo: è un accordo già preso. La commessa non ha colonne proprie, perché
raggiunge il preventivo da `PreventivoId`. Per una variante vale il preventivo principale.

### D4. Condizione usata: rate bloccate
Un preventivo inviato riporta la condizione, ma la fattura nascerà mesi dopo. Se le rate potessero cambiare, la fattura non rispetterebbe l'accordo. Perciò 409 se la condizione
è su almeno un preventivo o una fattura; nome e descrizione si cambiano, perché sono copiati sui documenti. Lo stesso vale per il codice di una modalità.
*Alternativa scartata*: copiare le rate su ogni documento, una tabella in più per un caso raro.

### D5. Scadenze prima dell'emissione
`GET /fatture/{id}` restituisce `scadenzeProposte` per una bozza, calcolate a ogni lettura e mai salvate. La pagina le mostra; "Modifica scadenze" le rende modificabili e
le invia a `emetti`. Senza modifiche `emetti` parte senza scadenze e il server le ricalcola. Se dopo una modifica manuale cambiano totale, data o condizione, la modifica si scarta e l'app lo dice.

### D6. Fatture ricevute
`FatturaLetta` riceve `ScadenzeDalFile`. Se è falso e il documento non è TD04, anteprima e conferma usano la condizione del fornitore. L'anteprima espone `scadenzeCalcolate`.
Un fornitore nuovo non ha condizione: vale la scadenza unica. Non si usa la predefinita dell'azienda, che è un accordo con i clienti.

### D7. Metodo proposto nello scadenzario
`MetodoPagamento` (Bonifico, Contanti, Carta, Altro) registra come si è pagato davvero e resta un enum. La proposta dipende dal codice: MP01 → Contanti; MP05 → Bonifico; MP08 → Carta;
gli altri → Altro; nessuna modalità → Bonifico. La modalità si legge dalla fattura emessa o dal fornitore, senza colonne su `Scadenze`: per i fornitori è un'indicazione, non un dato storico.

### D8. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`. Lettura per la Gestione e scrittura per l'Amministratore, come le aliquote IVA.

| Metodo | Path | Request → Response |
|---|---|---|
| GET | /gestione/condizioni-pagamento[/{id}] | elenco paginato, `?attivi=` → CondizioneDto |
| POST, PUT | /admin/condizioni-pagamento[/{id}] | CondizioneRequest → 201/200 CondizioneDto; 400, 409 |
| DELETE | /admin/condizioni-pagamento/{id} | → 204, oppure 200 `{ "disattivato": true }`; 400 se predefinita |
| GET | /gestione/condizioni-pagamento/{id}/esempio?data=&totale= | → `[{ data, importo }]` |
| GET; POST, PUT, DELETE | /gestione/modalita-pagamento · /admin/modalita-pagamento | `{ nome, codice, predefinita, attivo, xmin }` |
| GET, POST, PUT | /gestione/soggetti | in più i quattro id |
| GET, POST, PUT | /gestione/preventivi | in più `condizionePagamentoId?`, `modalitaPagamentoId?`; in risposta anche le descrizioni |
| GET, POST, PUT | /gestione/fatture | come sopra; in risposta `scadenzeProposte` |
| GET | /gestione/scadenze?modalitaId= | in più `modalita`, `metodoProposto` |
| POST | /gestione/fatture-fornitori/importazione/anteprima | in più `scadenzeCalcolate` |
| GET, PUT | /admin/impostazioni | senza `giorniPagamento` |

```json
{ "nome": "30/60 fine mese", "descrizione": "50% a 30 giorni e 50% a 60 giorni, fine mese", "predefinita": false, "attivo": true, "xmin": 0,
  "rate": [ { "percentuale": 50.00, "giorni": 30, "fineMese": true, "giorniDopo": 0 },
            { "percentuale": 50.00, "giorni": 60, "fineMese": true, "giorniDopo": 0 } ] }
```

Se in una richiesta mancano `condizionePagamentoId` o `modalitaPagamentoId`, in creazione vale la proposta di D3 e in modifica resta il valore attuale: una PWA non aggiornata non perde dati.
Il vecchio campo `modalitaPagamento` (codice) della richiesta è ignorato.

### D9. Dati iniziali
Condizioni: Rimessa diretta (0), 30 giorni (predefinita), 60 giorni, 30 giorni fine mese, 60 giorni fine mese, 30/60 fine mese, 30/60/90 fine mese (33,33 + 33,33 + 33,34).
Modalità: Bonifico MP05 (predefinita), Contanti MP01, Carta di pagamento MP08, Ri.Ba. MP12, Assegno MP02. `DatiInizialiAzienda` le crea per le aziende nuove, la migration per quelle esistenti.

## Risks / Trade-offs

- **[Mesi commerciali]** Qualche cliente può contare 30 giorni effettivi anche a fine mese. → Le scadenze si vedono e si correggono prima dell'emissione.
- **[IBAN sulla Ri.Ba.]** Oggi l'XML mette l'IBAN dell'azienda anche con MP12, dove la banca d'appoggio è del cliente. → Comportamento invariato; da chiedere al commercialista in
  `verifica-xml-fatture`, insieme a un XML di prova con due rate.
- **[Preventivi esistenti senza condizione]** Il testo libero non si può interpretare. → Le loro fatture propongono la condizione del cliente e l'Ufficio controlla la bozza.
- **[Due campi simili nel preventivo]** → Il testo libero si chiama "Altri accordi sul pagamento".

## Migration Plan

1. Migration `CondizioniPagamento`: crea le tabelle; inserisce i dati di D9 per ogni azienda. Se `GiorniPagamento` non corrisponde a una condizione iniziale crea "N giorni"; quella corrispondente
   diventa la predefinita (0 → "Rimessa diretta"). Collega le fatture alla modalità dal codice e le bozze alla condizione predefinita. Infine toglie `GiorniPagamento`.
2. Backup prima del rilascio. Prima l'API, poi il frontend.
3. Rollback: la migration inversa ricrea `GiorniPagamento` dai giorni della prima rata della predefinita e toglie tabelle e colonne. Le scadenze già create restano.
