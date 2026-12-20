## Context

Oggi il veicolo è sempre del cliente. Comprare e rivendere è un'ipotesi futura che toccherebbe
magazzino, IVA e fatture: qui si evita solo che il modello la impedisca.

## Goals / Non-Goals

**Goals**: un veicolo, una scheda, anche se cambia proprietario.

**Non-Goals**: acquisto e rivendita, scadenze di revisione e bollo, ricerca dei dati dalla targa.

## Decisions

### D1. Modello

`Veicolo`
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id, AziendaId | int | PK; UNIQUE (AziendaId, Id) |
| Targa | varchar(12) | NULL; maiuscola senza spazi; UNIQUE tra gli attivi |
| Telaio | varchar(17) | NULL; UNIQUE (AziendaId, Telaio) |
| Marca, Modello | varchar(60) | NOT NULL |
| Versione | varchar(60) | NULL, per esempio "L3H2" |
| Anno | smallint | NULL |
| MassaMassimaKg, MassaInOrdineDiMarciaKg | int | NULL; la seconda < della prima |
| PostiOmologati | smallint | NULL |
| Chilometri + ChilometriAl | int, date | NULL |
| Proprieta | smallint | Cliente = 1, Azienda = 2; default 1 |
| ProprietarioId | int | NULL, FK composita → Soggetto |
| Note | varchar(2000) | NULL |
| Attivo + audit | | |

CHECK: Proprieta = 1 ⇔ ProprietarioId valorizzato. Il CHECK ammette il valore 2, il validatore
no: attivarlo richiederà una change dedicata ma nessuna migrazione dei dati.

`ProprietaVeicolo`: VeicoloId, SoggettoId, Dal date, Al date NULL. Una sola riga aperta.

Almeno uno tra targa e telaio. Telaio di 17 caratteri: lettere e cifre senza I, O, Q. Telai più
corti (da 5 caratteri) ammessi per i mezzi d'epoca.

Portata disponibile = MassaMassimaKg − MassaInOrdineDiMarciaKg: sarà confrontata con il peso
dell'allestimento in `add-fascicolo-collaudo`.

### D2. Endpoint
| Metodo | Path |
|---|---|
| GET, POST | /gestione/veicoli |
| GET, PUT, DELETE | /gestione/veicoli/{id} |
| POST | /gestione/veicoli/{id}/passaggio `{ soggettoId, dal }` |
| GET | /gestione/soggetti/{id}/veicoli |

## Risks / Trade-offs

- I documenti restano del cliente che li ha commissionati, anche dopo il passaggio di proprietà.
