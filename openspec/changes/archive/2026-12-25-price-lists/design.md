## Context

Vedi proposal.md. Stato attuale rilevante:

- `Articolo.PrezzoListino` è l'unico prezzo di vendita. Lo leggono `PreventiviEndpoints.PropostaArticoloAsync`, `FattureEndpoints.ApplicaRigheAsync`, `CaricatoreConsuntivo.Proposta` (consuntivo, fattura a consuntivo, cruscotto) e la scelta dell'articolo nell'editor dei preventivi.
- Il preventivo si salva intero con `PUT`; le righe copiano i valori e hanno `ArticoloId`.
- `RigaFattura` **non** ha `ArticoloId` e l'editor delle fatture invia solo righe testuali.
- Esiste già `Allestimenti.Domain.Listino` (formule di margine e variazione %) e la pagina `gestione/articoli/listino` (aggiornamento % del prezzo base).

## Goals / Non-Goals

**Goals:** un solo punto in cui si determina il prezzo di un articolo; nessun importo dei documenti esistenti cambia.

**Non-Goals:** listini per la manodopera; variazione percentuale di listino; scaglioni per quantità; validità a date; importazione Excel dei prezzi di listino e del listino dei clienti; listini di acquisto (restano in `ArticoliFornitori`).

## Decisions

### D1 - Tabelle

`ListiniVendita` (`IDiAzienda`, audit con autore, `xmin`)

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | NOT NULL; UNIQUE (AziendaId, Id) per le FK composite |
| Nome | varchar(100) | NOT NULL; UNIQUE (AziendaId, Nome) |
| Descrizione | varchar(500) | NULL |
| Attivo | boolean | NOT NULL, default true |

`PrezziListinoVendita` (riga figlia, senza AziendaId; audit)

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| ListinoId | int | FK → ListiniVendita, cascade |
| ArticoloId | int | FK → Articoli, cascade; indice |
| Prezzo | numeric(12,2) | NOT NULL, CHECK ≥ 0 |

UNIQUE (ListinoId, ArticoloId). La cancellazione di un articolo è già ammessa solo se mai usato: un prezzo di listino non conta come utilizzo e si cancella con lui.

Colonne aggiunte, tutte `int NULL` (NULL = prezzo base):

- `Soggetti.ListinoId`, `Preventivi.ListinoId`, `Commesse.ListinoId`, `Fatture.ListinoId`: FK composita (AziendaId, ListinoId) → ListiniVendita(AziendaId, Id), restrict, con indice.
- `RigheFattura.ArticoloId`: FK → Articoli, restrict, con indice; va aggiunta anche a `VerificaUtilizzo`, così l'articolo fatturato si disattiva.

Nome `ListinoVendita` per non collidere con la classe `Listino`. La colonna `PrezzoListino` non si rinomina (import Excel e API invariati); cambia solo l'etichetta a video in "Prezzo base".

Alternativa scartata: listino come percentuale sul prezzo base. L'utente vuole prezzi per articolo.

### D2 - Determinazione del prezzo

```
prezzo(articolo, listino) = PrezziListinoVendita[listino, articolo].Prezzo ?? Articolo.PrezzoListino
importo riga = arrotonda(quantità × prezzo × (1 − sconto/100), 2)   // invariata
margine      = imponibile − costo totale                            // invariato
```

Un solo metodo (`PrezziVendita` in Api/Funzionalita) che, dati listino e id articoli, restituisce il dizionario dei prezzi; lo usano tutti i punti elencati in Context. Nel cruscotto si carica una volta per tutti i listini delle commesse lette, per non fare una query a commessa.

### D3 - Il listino è un valore esplicito della richiesta

Il client invia sempre `listinoId` (null = prezzo base) e lo preimposta dal cliente scelto; il server non lo deduce nelle richieste di creazione, altrimenti non si distinguerebbe "prezzo base" da "non indicato". Il server copia invece il listino nei documenti che genera lui: commessa da preventivo, variante, revisione, copia, acconto, saldo, nota di credito, fattura a consuntivo. Per un Intervento senza preventivo `ApriCommessaRequest` porta `listinoId`.

Validazione comune: il listino esiste nell'azienda ed è attivo, oppure è quello già sul documento o soggetto; altrimenti 400 su `listinoId`.

### D4 - Ricalcolo dentro il salvataggio

`PreventivoRequest` e `FatturaRequest` hanno `ricalcolaPrezzi` (default false). Se true, per le righe con articolo il server ignora il `prezzoUnitario` ricevuto e usa D2 con il listino della richiesta. Vale anche per le righe non ancora salvate, resta atomico e usa il controllo `xmin` esistente.

La domanda la fa il client, quando cambia il listino (o il cliente, con un predefinito diverso) e ci sono righe da articolo. Alternativa scartata: rotta `POST /{id}/listino`, che obbligherebbe a salvare la bozza prima di cambiare.

Cambiando listino senza ricalcolo, le righe nuove inviate senza prezzo ricevono comunque quello del nuovo listino.

### D5 - Endpoint

Tutti sotto `/api/v1/aziende/{aziendaId}/gestione` (policy Gestione). Errori come ProblemDetails.

| Metodo e path | Request | Response |
|---|---|---|
| GET `/listini?q&attivi&pagina&dimensione&ordina` | | pagina di `{id, nome, descrizione, attivo, numeroPrezzi}` |
| GET `/listini/{id}` | | `{id, nome, descrizione, attivo, xmin}`; 404 |
| POST `/listini` | `{nome, descrizione?}` | 201 scheda; 409 nome |
| PUT `/listini/{id}` | `{nome, descrizione?, attivo, xmin}` | 200; 409 |
| DELETE `/listini/{id}` | | 204 se cancellato o disattivato |
| GET `/listini/{id}/prezzi?q&categoriaId&soloImpostati&pagina` | | pagina di `{articoloId, codice, descrizione, unita, prezzoBase, prezzo?, costo?, margine?}` |
| PUT `/listini/{id}/prezzi/{articoloId}` | `{prezzo}` | 200 riga; 400 |
| DELETE `/listini/{id}/prezzi/{articoloId}` | | 204 |

Campi aggiunti:

- Soggetti: `listinoId` in richiesta e scheda.
- GET `/articoli/cerca?q&listinoId`: ogni voce ha anche `prezzo` (D2).
- GET `/preventivi/riga?articoloId&listinoId`: `prezzoUnitario` secondo D2.
- Preventivi: `listinoId`, `ricalcolaPrezzi` in richiesta; `listinoId`, `listino` (nome) in scheda.
- Commesse: `listinoId` in `ApriCommessaRequest` e `CommessaRequest`; `listinoId`, `listino`, `listinoModificabile` nella scheda di gestione (non in quella di Officina).
- Fatture: `listinoId`, `ricalcolaPrezzi` in richiesta; `listinoId`, `listino`, `listinoModificabile` in scheda; `articoloId` in `RigaFatturaRequest` (esiste) e in `RigaFatturaDto` (nuovo).

Il listino di una fattura è modificabile se `RigheModificabili` è vero. In una commessa il `PUT` con un listino diverso risponde 409 se ha un preventivo o una fattura.

### D6 - Interfaccia

Pagine `gestione/listini` (elenco) e `gestione/listini/:id` (dati e prezzi modificabili in riga), voce "Listini" nel menu accanto ad Articoli. Un componente condiviso di scelta del listino (listini attivi più quello del documento, con "Prezzo base") usato in soggetto, preventivo (anche nuovo), commessa (anche nuova) e fattura.

## Risks / Trade-offs

- [Riempire un listino con molti articoli è lungo] → filtro per categoria e modifica in riga; importazione rimandata a una change dedicata.
- [L'aggiornamento % del prezzo base non tocca i prezzi dei listini] → la pagina di aggiornamento lo dice.
- [Fatture in bozza esistenti senza `ArticoloId`] → il ricalcolo le lascia invariate, come righe scritte a mano.
- [Ricalcolo che sovrascrive prezzi ritoccati] → solo su conferma esplicita, con il numero di righe coinvolte.

## Migration Plan

Migration `Listini` solo additiva (tabelle e colonne NULL), senza dati da convertire. Rollback: si ripubblica l'API precedente; le colonne in più sono ignorate.
