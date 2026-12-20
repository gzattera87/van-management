# Allestimenti: guida al lavoro con OpenSpec

Gestionale per l'azienda di allestimenti camper di Mattia, al posto di Odoo. Nasce da una copia di green-sheets: il tag
`origine-green-sheets` conserva il codice di partenza.

## Stato al 20 dicembre 2026

- **Rilascio 1, fare preventivi**: completato e archiviato (6 change).
- **Rilasci 2 e 3**: specifiche pronte in `openspec/changes/`, da eseguire nell'ordine qui sotto.

## Change da eseguire

**Rilascio 2: commesse e fatture. Dopo le prime due Odoo si può spegnere.**

| # | Change | Cosa aggiunge | Dipende da |
|---|---|---|---|
| 7 | `add-ordini-commesse` | commesse, budget, fasi, varianti, acconti, foto, area Officina | |
| 8 | `add-fatturazione` | fatture, note di credito, XML FatturaPA, scadenze d'incasso | 7 |
| 9 | `add-registrazione-ore` | ore, assenze, chiusura del mese, prospetto, uso senza rete | 7 |
| 10 | `add-magazzino` | movimenti, giacenze, costo medio, prelievi, inventario | 7, 9 |
| 11 | `add-consuntivo` | margine di commessa, costi esterni, fattura a consuntivo, cruscotto | 8, 9, 10 |
| 12 | `add-pianificazione` | calendario, posti in officina, simulazione, agenda, notifiche | 9 |

**Rilascio 3: completamento**

| # | Change | Cosa aggiunge | Dipende da |
|---|---|---|---|
| 13 | `add-acquisti` | da ordinare, ordini a fornitori, arrivi | 10, 11 |
| 14 | `add-scadenzario` | incassi, pagamenti, fatture dei fornitori da XML, previsione | 8 |
| 15 | `add-stipendi` | compensi mensili, costo orario effettivo | 9, 14 |
| 16 | `add-fascicolo-collaudo` | documenti per il collaudo, peso dell'allestimento | 7, 10 |

L'ordine consigliato è quello dei numeri. Se serve, 14 e 16 si possono anticipare quando le loro dipendenze sono archiviate.

## Come procedere

1. `openspec list` e `openspec validate --all --strict`.
2. Rileggi la change, poi `/opsx:apply <nome>` sul branch omonimo; test verdi; `/opsx:archive <nome>`.
3. Rileggi la change successiva prima di applicarla: è stata scritta prima che esistesse il codice di quelle in mezzo. Se
   qualcosa è cambiato, aggiorna prima la spec e poi il codice.

## Verifiche che non può fare il codice

| Quando | Cosa | Chi |
|---|---|---|
| Prima di inserire dati reali | Scegliere il database di produzione (oggi l'app usa il branch Neon `dev`, vedi `RIPRESA-SETUP.md`) | tu |
| Prima di `add-fatturazione` | Ultimo numero di fattura, formato, due XML emessi con Odoo | Mattia |
| Durante `add-fatturazione` | Nature IVA, bollo, scomputo degli acconti, termini; tre XML di prova | commercialista |
| Prima di disdire Odoo | Esportare fatture, articoli, clienti e fornitori; capire dove sono conservate a norma le fatture emesse | Mattia, commercialista |
| Prima di `add-registrazione-ore` | Informare i dipendenti dei dati raccolti; costo orario di ciascuno | Mattia |
| Prima di `add-magazzino` | Primo inventario; quali articoli gestire a magazzino | Mattia |
| Prima di `add-fascicolo-collaudo` | Elenco dei documenti per tipo di pratica | tecnico delle pratiche |

## Decisioni prese

| Tema | Decisione | Dove |
|---|---|---|
| Ordine | Non è un'entità: è la conferma d'ordine della commessa | `add-ordini-commesse` D1 |
| Varianti | Sono preventivi legati alla commessa, con quantità anche negative | `add-ordini-commesse` D5 |
| Fatture | XML caricato a mano sul portale; numero solo all'emissione | `add-fatturazione` D3, D7 |
| Ore | Una riga per attività, senza cronometro né GPS | `add-registrazione-ore` D1 |
| Magazzino | Costo medio ponderato; giacenza negativa ammessa con avviso | `add-magazzino` D2, D3 |
| Minuteria | Non gestita a magazzino: nel consuntivo vale il previsto | `add-consuntivo` D2 |
| Costo reale | Solo l'Amministratore; l'Ufficio vede costi standard | `add-consuntivo` D3 |
| Posti in officina | Nella pianificazione, non nel fascicolo | `add-pianificazione` D3 |
| Stipendi | Fuori dallo scadenzario dell'Ufficio | `add-stipendi` D3 |
| Veicoli dell'azienda | Previsti dal modello, funzione spenta | spec `veicoli` |

## Domande ancora aperte

| Domanda | Serve prima di | Scelta provvisoria |
|---|---|---|
| Quando si rinnova Odoo? | `add-fatturazione` | nessuna |
| Il fatturato supera 1 milione di dollari l'anno? (licenza QuestPDF, già in uso) | uso reale | si resta su QuestPDF |
| Acconti a percentuale fissa? | `add-ordini-commesse` | si propone il piano dell'ultima commessa |
| Quanti veicoli stanno in officina? | `add-pianificazione` | controllo spento finché il dato manca |
| L'Ufficio può emettere fatture, o solo Mattia? | `add-fatturazione` | anche l'Ufficio |
