## Decisions

### Tabelle
#### ContrattoCanone
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| ClienteId | int | NOT NULL; FK composita (AziendaId, ClienteId) → Cliente |
| ImportoMensile | numeric(12,2) | NOT NULL, CHECK > 0 |
| Dal | date | NOT NULL (primo giorno del mese) |
| Al | date | NULL (ultimo giorno del mese) |
| ComprendeTrasferte | boolean | NOT NULL default true |
| ComprendeAttrezzature | boolean | NOT NULL default false |
| Note | varchar(500) | NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Vincolo di non sovrapposizione: `EXCLUDE USING gist (ClienteId WITH =, daterange(Dal, Al, '[]') WITH &&)`
(estensione `btree_gist`).

#### ContrattoCanoneAttivita
(ContrattoCanoneId, TipoAttivitaId) con Id identity e UNIQUE sulla coppia;
il validatore verifica che le attività siano dell'azienda corrente.

#### ReportClienteMese (colonne aggiunte)
`ContrattoCanoneId int NULL`, `ImportoCanone numeric(12,2) NOT NULL default 0`,
`ImportoExtra numeric(12,2) NOT NULL default 0`, `ValoreConsuntivoCompreso numeric(12,2) NULL`.

### Calcolo nel `ReportClienteBuilder`
```
compreso(riga)      = contratto != null && riga.TipoAttivitaId ∈ attivitaComprese
compreso(utilizzo)  = contratto.ComprendeAttrezzature
compreso(trasferta) = contratto.ComprendeTrasferte
imponibile          = ImportoCanone + Σ importi non compresi
valoreCompreso      = Σ importi compresi   (solo admin)
```
Il canone del mese è modificabile nel report finché il mese non è chiuso
(`PUT …/clienti/{id}/canone { importo }`), per ratei o sconti.

### Endpoint
| Metodo | Path |
|---|---|
| GET/POST | /api/v1/aziende/{aziendaId}/admin/clienti/{id}/canoni |
| PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/canoni/{id} |
| PUT | /api/v1/aziende/{aziendaId}/admin/periodi/{anno}/{mese}/clienti/{clienteId}/canone |
