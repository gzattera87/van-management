## Context

Il `Cliente` di green-sheets ha indirizzi multipli con distanze. Qui i lavori si fanno in
officina: basta un indirizzo di fatturazione e, se diverso, uno di consegna.

## Goals / Non-Goals

**Goals**: nessun doppione tra i tre ruoli; dati pronti per l'XML FatturaPA.

**Non-Goals**: invio di email di marketing, punteggi, condizioni commerciali per cliente.

## Decisions

### D1. Modello

`Soggetto`
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id, AziendaId | int | PK; UNIQUE (AziendaId, Id) |
| Forma | smallint | Privato = 1, Azienda = 2, Ente = 3 |
| StatoCliente | smallint | NULL, Potenziale = 1, Cliente = 2 |
| Fornitore | bool | CHECK: Fornitore oppure StatoCliente valorizzato |
| Denominazione | varchar(120) | per Azienda ed Ente |
| Nome, Cognome | varchar(60) | per Privato |
| PartitaIva | varchar(28) | NULL |
| IdPaese | char(2) | default IT |
| CodiceFiscale | varchar(16) | NULL |
| CodiceSdi | varchar(7) | NULL |
| Pec, Email | varchar(256) | NULL |
| Telefono | varchar(30) | NULL |
| Via, Cap, Comune, Provincia | | NULL finché è Potenziale |
| ConsegnaDiversa + indirizzo | | NULL |
| Origine | varchar(60) | come ci ha conosciuto |
| ProssimoContatto | date | NULL |
| Note | varchar(2000) | NULL |
| Attivo + audit | | |

UNIQUE (AziendaId, IdPaese, PartitaIva) e (AziendaId, CodiceFiscale) dove valorizzati.
Nome, cognome e denominazione restano separati perché l'XML li richiede in campi diversi.

`ContattoSoggetto`: SoggettoId, Nome, Ruolo, Telefono, Email, Principale.
`NotaSoggetto`: SoggettoId, Data timestamptz, Testo varchar(2000), CreatoDaId.
`ArticoloFornitore`: AziendaId, ArticoloId, SoggettoId, CodiceFornitore varchar(40), Prezzo
numeric(12,4), GiorniConsegna smallint NULL, Preferito, AggiornatoIl date.
UNIQUE (ArticoloId, SoggettoId); un solo preferito per articolo.

### D2. Regole
- Potenziale: bastano un nome e un recapito. Passando a Cliente non si richiedono subito i dati
  fiscali; `add-fatturazione` li pretenderà alla prima fattura, indicando cosa manca.
- `StatoCliente` passa a Cliente a mano o all'accettazione di un preventivo. Non torna indietro
  se esistono documenti accettati.
- Partita IVA italiana: 11 cifre con controllo. Estera: solo lunghezza.
- Somiglianza: al salvataggio si segnalano soggetti con stessa email, telefono o nome simile,
  senza bloccare.

### D3. Endpoint
| Metodo | Path |
|---|---|
| GET, POST | /gestione/soggetti?ruolo=cliente\|potenziale\|fornitore |
| GET, PUT, DELETE | /gestione/soggetti/{id} |
| POST | /gestione/soggetti/{id}/diventa-cliente |
| GET | /gestione/soggetti/simili?nome=&email=&telefono= |
| POST, PUT, DELETE | /gestione/soggetti/{id}/contatti/{contattoId?} |
| GET, POST | /gestione/soggetti/{id}/note |
| GET | /gestione/soggetti/da-ricontattare |
| GET, PUT, DELETE | /gestione/articoli/{id}/fornitori/{soggettoId?} |

## Risks / Trade-offs

- Dati personali di potenziali che non diventano clienti: si possono cancellare davvero se non
  hanno documenti. Per quanto tempo tenerli lo decide l'azienda.
