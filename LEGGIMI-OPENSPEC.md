# Allestimenti: guida al lavoro con OpenSpec

Gestionale per l'azienda di allestimenti camper di Mattia, al posto di Odoo. Nasce da una copia
di green-sheets: stesso stack, stesse convenzioni, database e progetto Google separati.
"Allestimenti" è un nome provvisorio: per cambiarlo, sostituiscilo qui e nelle change prima di iniziare.

## Cosa contiene

```
openspec/
  config.yaml                contesto, convenzioni e regole per l'AI
  specs/                     4 capability di green-sheets che restano valide
  changes/                   Rilascio 1, da eseguire in ordine
    setup-da-green-sheets/   1. copia, pulizia, ruolo Ufficio, elenchi, backup
    add-articoli/            2. articoli, categorie, lavorazioni, aliquote, import
    add-soggetti/            3. clienti, fornitori, potenziali
    add-veicoli/             4. veicoli e proprietari
    add-distinte-base/       5. materiali, fasi, versioni, calcoli
    add-preventivi/          6. editor, opzioni, revisioni, PDF
```

## Come procedere

1. Esegui la copia del repository descritta in `setup-da-green-sheets/design.md`, punto D1.
2. Nel nuovo repository **cancella** la cartella `openspec/` e metti al suo posto quella di questo
   pacchetto. Sostituisci anche `LEGGIMI-OPENSPEC.md`. La storia resta nel tag `origine-green-sheets`.
3. Controlla con `openspec list` e `openspec validate --all --strict`.
4. Per ogni change, in ordine: rileggila, `/opsx:apply <nome>`, test verdi, `/opsx:archive <nome>`.
5. Prima di archiviare `add-preventivi` prova l'editor con Mattia su due preventivi veri.

Se cambi idea su un comportamento, aggiorna prima la spec e poi il codice.

## Decisioni prese

| Tema | Decisione | Motivo |
|---|---|---|
| Odoo | Si sostituisce | Costi difficilmente sostenibili |
| Fatture | Le emette Mattia; l'app genera l'XML, lui lo carica sul portale | È già il suo modo di lavorare, ed è gratuito |
| Tipi di lavoro | Commessa di Allestimento o di Intervento | Fa sia allestimenti completi sia piccole manutenzioni |
| Veicoli | Sempre del cliente; il modello prevede quelli dell'azienda, non attivi | Comprare e rivendere è solo un'ipotesi futura |
| Frontend | Una sola PWA, aree Gestione e Officina | Un solo codice da mantenere |
| Ruoli | Amministratore, Ufficio, Operatore | L'Ufficio non vede costi individuali e stipendi |

## Prossimi rilasci

Le change successive sono solo tracciate: conviene scriverle dopo la prova del Rilascio 1.

**Rilascio 2: commesse e fatture. Alla fine Odoo si può spegnere.**

7. `add-ordini-commesse`: dal preventivo accettato nasce la commessa con budget congelato, fasi,
   varianti e foto. La commessa di Intervento si apre anche senza preventivo, con cliente,
   veicolo e descrizione.
8. `add-fatturazione`: acconti, saldo, note di credito, XML FatturaPA validato sullo schema
   ufficiale, stato "caricata sul portale". La numerazione continua quella in uso. Una commessa di
   Intervento si fattura a consuntivo.
9. `add-registrazione-ore`: `Intervento` di green-sheets riportato su commessa e fase, assenze,
   chiusura del mese, coda offline, area Officina.
10. `add-magazzino`: movimenti, prelievi su commessa, inventario iniziale, costo medio ponderato.
11. `add-consuntivo`: budget, costi effettivi e margine per commessa.
12. `add-pianificazione`: planner e simulazione di green-sheets sulle fasi di commessa.

**Rilascio 3: completamento**

13. `add-acquisti`: ordini a fornitori, arrivi, sotto scorta.
14. `add-scadenzario`: incassi e pagamenti.
15. `add-stipendi`: importi del consulente, solo per l'Amministratore.
16. `add-fascicolo-collaudo`: documenti configurabili, peso, posti in officina.

La fatturazione è anticipata al Rilascio 2 perché è ciò che permette di smettere di pagare Odoo.
Se il contratto scade prima, nel frattempo le fatture si possono compilare direttamente sul
portale dell'Agenzia delle Entrate.

## Domande ancora aperte

| Domanda | Serve prima di | Scelta provvisoria |
|---|---|---|
| Quando si rinnova Odoo e quali dati vanno esportati? | subito | nessuna |
| Il fatturato supera 1 milione di dollari l'anno? (licenza QuestPDF) | `add-preventivi` | QuestPDF dietro interfaccia |
| L'account di fatturazione Google è di Mattia o tuo? | `setup-da-green-sheets` | da decidere |
| Quante persone usano l'app, e c'è chi fa solo ufficio? | `setup-da-green-sheets` | ruolo Ufficio previsto |
| Manodopera a ore, a corpo o inclusa nell'articolo? | `add-preventivi` | tutte e tre possibili |
| Ha distinte già scritte? | `add-distinte-base` | si parte dai moduli più venduti |
| Usa aliquote diverse dal 22%? | `add-articoli` | 22, 10 e 4 configurabili |
| Acconti a percentuale fissa o ad avanzamento? | `add-fatturazione` | nessuna |
| Giacenze di tutto o solo dei componenti di valore? | `add-magazzino` | scelta per articolo |

Prima di spegnere Odoo esporta articoli, clienti, fornitori, fatture in PDF e XML, e verifica con
il commercialista dove sono conservate a norma le fatture già emesse.
