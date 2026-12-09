# Rapportini — guida al lavoro con OpenSpec

App per aziende di cura del verde e progettazione giardini: ogni dipendente
registra dal telefono il lavoro del giorno, a fine mese l'amministratore verifica,
chiude il mese e ottiene il report per cliente da fatturare.
Si parte con l'azienda di Stefano (4-5 dipendenti), ma il modello è
**multi-azienda** fin dalla prima migration, per poter offrire l'app ad altre
imprese senza migrare i dati.

Stesso stack e stesse convenzioni di gestione-casa: Ionic 9 + Angular 22,
.NET 10 Minimal API, PostgreSQL su Neon, Firebase Auth e Hosting, Cloud Run.
L'`Azienda` ha il ruolo che in gestione-casa ha l'`Abitazione`.

## Cosa contiene questa cartella

```
openspec/
  config.yaml                    contesto di progetto e regole per l'AI
  changes/
    setup-fondamenta/            1. soluzione, Utente/Azienda/Dipendente, azienda nella rotta, ruoli, piattaforma, deploy
    add-anagrafiche/             2. dipendenti e tariffe, attività, attrezzature e materiali, mezzi, impostazioni
    add-clienti/                 3. clienti, indirizzi 1:n, sede, geocodifica e distanze
    add-interventi/              4. rapportino: interventi, righe attività, attrezzature, trasferta, importi
    add-inserimento-rapido/      5. GPS, recenti, "come l'ultima volta", copia giornata, squadra
    add-chiusura-mensile/        6. stati del mese, anomalie, ricalcolo, report per cliente, PDF, Excel, fatturazione
    add-offline/                 7. inserimento senza rete con coda e invio automatico
    add-assenze-ore-paghe/       8. ferie, permessi, malattia, maltempo; prospetto ore per il consulente
    add-promemoria/              9. notifiche push: "non hai registrato oggi", proposte di squadra, chiusura mese
    add-canoni-clienti/         10. canone mensile fisso con lavori extra a consuntivo
    add-dashboard/              11. fatturato, €/ora per cliente, margine, attrezzature
```
Ogni change ha `proposal.md` (perché), `specs/` (cosa: requisiti + scenari),
`design.md` (come: tabelle, endpoint, formule) e `tasks.md` (checklist).
`openspec/specs/` è vuota: si riempie archiviando le change.

## Modello dati (tutte le PK sono `int` identity)

```
Utente (account globale: Firebase UID, email, GestorePiattaforma)
   1──* Dipendente *──1 Azienda      (Dipendente = persona nell'azienda: ruolo, tariffe;
                                       UtenteId collegato per email al primo accesso)

Azienda (anagrafica + parametri: sede, €/km, IVA, arrotondamento, promemoria)
   1──* TipoAttivita (TariffaOraria?)   Attrezzatura (Orario|Unitario)   Mezzo (CostoKm)
   1──* Cliente 1──* IndirizzoCliente (coordinate, DistanzaKm dalla sede dell'azienda)
   1──* Intervento ── Dipendente, Data, Cliente+Indirizzo, Mezzo?   (FK composite con AziendaId)
           1──* RigaAttivita          (Minuti, TariffaApplicata, Importo)
           1──* UtilizzoAttrezzatura  (Quantita, CostoApplicato, Importo)
           1──* PropostaIntervento    (ai colleghi di squadra)
   1──* PeriodoMensile (Aperto → InVerifica → Chiuso) 1──* ReportClienteMese
   1──* Assenza, ContrattoCanone
```

Regole chiave:
- **Azienda nella rotta**: `/api/v1/aziende/{aziendaId}/...` e `/.../admin/...`.
  Chi non è dipendente attivo dell'azienda riceve 404; un riferimento a
  un'entità di un'altra azienda → 400. Global query filter su `AziendaId` e FK
  composite (AziendaId, XId) sulle tabelle principali.
- Un utente può lavorare in più aziende con ruoli diversi; il selettore compare
  solo se ne ha più di una.
- **Gestore della piattaforma** (l'email di bootstrap): crea aziende e ne indica
  il primo amministratore, ma non vede i dati delle aziende di cui non è dipendente.
- **Gli operatori vedono e modificano solo i propri interventi e non vedono mai
  prezzi né importi** (DTO distinti per operatore e admin).
- Gli importi li calcola solo il server e **si storicizzano sulla riga**: cambiare
  un listino non tocca i mesi chiusi; nei mesi aperti c'è il "Ricalcola".
- Tariffa manodopera = tariffa dell'attività se presente, altrimenti CostoOrario del dipendente.
- **Trasferta** solo per chi indica il mezzo: una squadra sullo stesso furgone
  genera una trasferta sola. Km = distanza dalla sede × 2 (A/R), o km manuali.
- Distanze calcolate **una volta** al salvataggio dell'indirizzo (Google Maps
  Geocoding + Routes, sotto la soglia gratuita condivisa tra le aziende).
- Mese **In verifica**: gli operatori non modificano più; **Chiuso**: nessuno modifica.
  Ogni azienda chiude i propri mesi.

## Come procedere

1. Installa la CLI (`npm install -g @fission-ai/openspec@latest`), crea il repo
   (es. `gestione-verde`) e lancia `openspec init`, scegliendo il tuo assistente AI.
2. Copia `config.yaml` e `changes/` dentro la cartella `openspec/` generata.
3. `openspec list` e `openspec validate --all` per controllare la struttura.
4. Rivedi la prima change: `openspec show setup-fondamenta`; correggi a mano o
   ragionaci con l'assistente via `/opsx:explore`.
5. Implementa con `/opsx:apply setup-fondamenta`; a test verdi
   `/opsx:archive setup-fondamenta`.
6. Ripeti nell'ordine 1→11. Vincoli: 1-6 in sequenza; `add-promemoria` dopo
   `add-assenze-ore-paghe` (non avvisa chi è in ferie); `add-canoni-clienti` e
   `add-dashboard` dopo `add-chiusura-mensile`; `add-offline` può andare
   ovunque dopo la 5.

Regola d'oro: se durante lo sviluppo cambi idea su un comportamento, aggiorna
prima la spec della change, poi il codice.

## Decisioni prese

- Multi-azienda con colonna `AziendaId` (non database o schema separati); per ora
  una sola azienda, nuove aziende create dal Gestore della piattaforma.
  Fuori ambito: registrazione self-service, piani a pagamento, branding per azienda.
- Accettate tutte le funzionalità proposte tranne le foto prima/dopo il lavoro.

## Domande da chiudere con Stefano prima di partire

Le specifiche fanno una scelta per ciascuna; cambiarle è facile adesso, costoso dopo.

1. **Costo orario del dipendente**: è il prezzo addebitato al cliente (scelta
   attuale) o il costo aziendale? Le specifiche prevedono entrambi: `CostoOrario`
   (al cliente) e `CostoInternoOrario` (facoltativo, solo per il margine).
2. **Tariffe per attività**: va bene che un'attività (es. Progettazione) possa
   avere una tariffa propria che prevale su quella della persona?
3. **Listini per cliente** (sconti, prezzi concordati): esclusi per ora.
4. **Trasferta**: addebito per ogni visita calcolato dalla sede, andata e ritorno,
   anche se in un giro si fanno più clienti. È così che fattura oggi?
5. **Giorni lavorativi** per l'anomalia "giorno senza ore": lunedì-venerdì. Il sabato?
6. **Fatturazione elettronica**: l'app prepara report ed Excel, la fattura resta
   nel gestionale attuale. Quale usa? Si può aggiungere un export nel suo formato di import.
7. **Accesso**: tutti hanno un account Google? Per chi non ce l'ha c'è email e password.
