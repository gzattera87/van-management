## Why

Mattia lavora anche con professionisti a partita IVA: stanno in officina come i dipendenti, ma non sono assunti e fatturano. Oggi l'app li copre a metà.
Come **fornitori** hanno fatture, scadenze e costi di commessa, ma non ore, pianificazione né accesso. Come **dipendenti** hanno tutto questo, ma finiscono
negli stipendi e nel prospetto per il consulente del lavoro, e niente li collega alle loro fatture.

## What Changes

- **Rapporto della persona**: Dipendente o Collaboratore. Il collaboratore è collegato al suo fornitore in anagrafica, da cui vengono partita IVA, fatture e pagamenti.
- **In officina come gli altri**: invito, area Officina, ore, agenda e pianificazione funzionano senza differenze, con il ruolo Operatore.
- **Fuori dalle paghe**: niente stipendi, niente costo orario effettivo, niente file per il consulente del lavoro.
- **Compenso a ore**: tariffa concordata con decorrenza, con lo stesso meccanismo del costo orario.
- **Compenso a corpo** su una commessa: un costo esterno intestato al collaboratore. Le sue ore su quella commessa restano per i tempi, ma non generano altro costo
  né righe nella fattura a consuntivo.
- **Indisponibilità** al posto di ferie, permessi e malattia; niente promemoria né anomalie nei giorni in cui non era previsto.
- **Riepilogo dei collaboratori**: compenso maturato, a ore e a corpo, confrontato con le fatture ricevute.

Chi consegna un lavoro finito e fattura, senza lavorare in officina, resta un normale fornitore con un costo di tipo "Lavorazione esterna": per lui non cambia nulla.

## Capabilities

### New Capabilities

- `collaboratori`: professionisti a partita IVA che lavorano in officina, il loro compenso a ore o a corpo e il riepilogo rispetto alle fatture.

### Modified Capabilities

- `assenze`: per un collaboratore si registra solo l'indisponibilità.
- `consuntivo-commessa`: costi esterni a corpo di un collaboratore; le ore comprese nel corpo non si contano due volte, né nei costi né nella fattura a consuntivo.
- `periodi`: anomalie adatte a chi non lavora tutti i giorni; la tariffa non serve per le ore a corpo.
- `promemoria`: il collaboratore riceve il promemoria delle ore solo se quel giorno aveva un lavoro pianificato.
- `prospetto-ore`: i collaboratori sono a parte nella pagina e assenti dal file per il consulente.
- `soggetti`: un fornitore collegato a un collaboratore non si cancella e resta fornitore.
- `stipendi`: solo i dipendenti assunti.

## Impact

- Migration `Collaboratori`: due colonne su `Dipendenti`, una su `CostiCommessa`. Le persone già presenti restano dipendenti.
- API: campi in più su dipendenti, nomi dei dipendenti, costi di commessa, prospetto, consuntivo e `/me`; nuova rotta del riepilogo.
- Frontend: scheda ed elenco dei dipendenti, costi di commessa, ore del mese, assenze in Officina, nuova pagina "Collaboratori".
- **Fuori da questa change**: la ritenuta d'acconto nelle fatture ricevute (vedi design, Risks).
