## Goals / Non-Goals

**Goals**: un numero di margine di cui fidarsi, o l'elenco di ciò che manca per averlo.

**Non-Goals**: ripartizione dei costi generali (affitto, utenze), contabilità analitica, bilancio.

## Decisions

### D1. Modello
`CostoCommessa` (`IDiAzienda`): Id, AziendaId, CommessaId, Tipo (LavorazioneEsterna 1, AcquistoDiretto 2, Altro 3), Descrizione
varchar(200), FornitoreId NULL, Data, Importo numeric(12,2) > 0 (imponibile), Riferimento varchar(60), audit, autore.

`ConsuntivoCommessa`: CommessaId UNIQUE, ChiusoIl, ChiusoDaId, Ricavo, CostoManodopera, CostoMateriali, CostoAltro numeric(12,2), Minuti,
Parziale bool. Fotografia alla chiusura.

### D2. Formule (`CalcolatoreConsuntivo`, puro)
```
manodopera  = Σ arrotonda(minuti / 60 × costo orario)       costo applicato se il mese è chiuso, altrimenti in vigore
materiali   = −Σ Valore dei movimenti della commessa        prelievi, resi e storni
            + Σ voci di budget di articoli non gestiti a magazzino
altro       = Σ CostoCommessa
ricavo      = RicavoPrevisto                                 commessa con preventivo
            = Σ imponibili fatturati − note di credito       Intervento senza preventivo, già fatturato
            = totale della proposta a consuntivo             Intervento senza preventivo, da fatturare
margine     = ricavo − manodopera − materiali − altro
```
Esempio: ricavo 1.061,50 e budget 701,20. Effettivi: 195 minuti a 25,50 = 82,88; batteria 620,00 e 12 m di cavo a 1,20 = 634,40.
Costo 717,28, margine **344,22** contro i 360,30 previsti.

Gli articoli non gestiti a magazzino contano per il valore previsto: nessuno registra quante viti ha usato.

Il risultato è "parziale", con l'elenco delle cause, se ci sono ore senza costo orario, movimenti senza costo o voci di budget
senza costo.

### D3. Due viste del costo della manodopera
L'Ufficio non può vedere i costi orari individuali. Su una commessa con una sola persona il costo effettivo diviso le ore li
rivelerebbe. Quindi:
- `/gestione/.../consuntivo`: manodopera al costo standard della lavorazione, indicato come "stima a costi standard".
- `/admin/.../consuntivo`: manodopera al costo reale.

La fotografia alla chiusura contiene il costo reale e si legge solo da `/admin`.

### D4. Proposta di fattura a consuntivo
Solo per Interventi senza preventivo. Crea una bozza (`add-fatturazione`) con:
- materiali: prelevato netto × listino corrente, una riga per articolo;
- manodopera: ore per lavorazione × tariffa oraria;
- costi esterni: importo × (1 + ricarico / 100), con ricarico chiesto al momento, predefinito 0;
- articoli senza magazzino e servizi: si aggiungono a mano nella bozza.

### D5. Chiusura
Ammessa per commesse Consegnate. Se è parziale o restano importi da fatturare serve una conferma. Dopo la chiusura ore, prelievi
e costi sulla commessa danno 409. Riapre l'Amministratore, con motivo.

### D6. Endpoint
| Metodo | Path |
|---|---|
| GET | /gestione/commesse/{id}/consuntivo · /admin/commesse/{id}/consuntivo |
| GET, POST, PUT, DELETE | /gestione/commesse/{id}/costi |
| POST | /gestione/commesse/{id}/fatture/consuntivo `{ ricaricoEsterni }` |
| POST | /admin/commesse/{id}/consuntivo/chiudi · /riapri |
| GET | /gestione/cruscotto · /admin/cruscotto?dal=&al= |

### D7. Cruscotto
Gestione: commesse per stato, in ritardo sulla consegna, ore previste ed effettive, residuo da fatturare, fatturato del mese.
Amministratore, in più: margine per commessa e per tipo, scostamento medio delle ore per lavorazione (utile a correggere le distinte),
costo delle attività interne. I mesi e le commesse non chiusi sono segnalati come provvisori.

## Risks / Trade-offs

- Il margine ignora i costi generali: l'app lo chiama "margine di commessa" e lo spiega.
- La qualità dipende da ore e prelievi registrati: l'app mostra le commesse consegnate con zero ore o zero prelievi.
