## Goals / Non-Goals

**Goals**: distinte semplici da compilare, calcolo sempre aggiornato sui costi correnti.

**Non-Goals**: cicli di produzione con macchine, varianti configurabili, disegni CAD.

## Decisions

### D1. Modello

`DistintaBase`: Id, AziendaId, ArticoloId, Versione smallint, Stato (Bozza = 1, Attiva = 2,
Archiviata = 3), Note varchar(2000), AttivataIl, audit. UNIQUE (ArticoloId, Versione); UNIQUE
(ArticoloId) WHERE Stato = 2; UNIQUE (ArticoloId) WHERE Stato = 1.

`RigaDistinta`: Id, DistintaBaseId, ArticoloId, Quantita numeric(10,3) > 0, ScartoPercento
numeric(5,2) 0..100, Note varchar(200), Ordine.

`FaseDistinta`: Id, DistintaBaseId, TipoLavorazioneId, Descrizione varchar(200), Minuti int > 0, Ordine.

Solo la Bozza si modifica. Attiva e Archiviata sono in sola lettura.

### D2. Calcolo (`CalcolatoreDistinta`, puro, in Domain)
Per un assieme, ricorsivamente:
```
quantitaConScarto = quantita × (1 + scarto / 100)
costoMateriali    = Σ quantitaConScarto × costo unitario del componente
costoLavoro       = Σ minuti / 60 × costoOrarioStandard
costo             = costoMateriali + costoLavoro
prezzoSuggerito   = Σ quantitaConScarto × prezzo unitario + Σ minuti / 60 × tariffaOraria
peso              = Σ quantita × peso unitario          (senza scarto)
```
Componente Assieme con distinta attiva: costo, prezzo e peso unitari sono quelli calcolati della
sua distinta. Senza distinta attiva: i valori dell'articolo. Si arrotonda solo il risultato
finale, a 2 decimali.

Esempio: 1 batteria (costo 610,00, listino 890,00), 10 m di cavo con scarto 10% (1,20 / 2,50 al
metro), 180 minuti di impianto elettrico (26,00 / 48,00 €/h). Costo = 610,00 + 13,20 + 78,00 =
**701,20**. Prezzo suggerito = 890,00 + 27,50 + 144,00 = **1.061,50**.

Valori mancanti: il costo è "parziale" e si elencano i componenti senza costo. Lo stesso per il peso.

Il prezzo di vendita resta il listino dell'articolo: il calcolo lo affianca e propone di
aggiornarlo, non lo cambia.

### D3. Cicli
All'attivazione e all'aggiunta di una riga si visita il grafo delle distinte attive e in bozza:
se l'articolo compare tra i propri componenti → 400 con il percorso. Profondità massima 5.

### D4. Endpoint
| Metodo | Path |
|---|---|
| GET | /gestione/articoli/{id}/distinte |
| POST | /gestione/articoli/{id}/distinte `{ copiaDa? }` |
| GET, PUT, DELETE | /gestione/distinte/{id} (PUT salva intera la bozza) |
| POST | /gestione/distinte/{id}/attiva |
| GET | /gestione/distinte/{id}/calcolo |
| GET | /gestione/articoli/{id}/usato-in |

## Risks / Trade-offs

- Il calcolo usa i costi di oggi: riaprendo una versione vecchia il costo può cambiare. È voluto;
  il costo storico resta nel preventivo, che lo congela.
- Se oggi le distinte non sono scritte, conviene partire dai 3-5 moduli più venduti.
