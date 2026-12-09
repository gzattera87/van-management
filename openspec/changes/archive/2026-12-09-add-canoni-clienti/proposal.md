## Why

Molti clienti della manutenzione del verde (condomini, aziende, ville seguite tutto
l'anno) pagano un **canone mensile fisso** invece che a ore. Per loro il report
deve mostrare il canone più gli eventuali lavori extra non compresi (abbattimento
di un albero, nuova siepe), e il titolare deve poter capire se il canone copre
davvero le ore che ci si spendono.

## What Changes

- **Contratto di canone** per cliente: importo mensile, periodo di validità, quali
  attività sono comprese, se comprende trasferte e attrezzature.
- Nel report del mese: riga "Canone mensile" + voci **extra canone** valorizzate a
  consuntivo (attività non comprese, attrezzature e trasferte se non comprese).
- **Valore a consuntivo** di quanto compreso nel canone, visibile solo
  all'amministratore e mai nel PDF per il cliente, per confrontarlo con il canone.
- Il canone si addebita anche nei mesi senza interventi, se il contratto è attivo.

## Capabilities

### New Capabilities
- `canoni`: contratti di canone e loro applicazione nel mese.

### Modified Capabilities
- `report-clienti`: report con canone ed extra; clienti a canone senza interventi nel riepilogo.

## Impact
- Migration: tabelle `ContrattoCanone`, `ContrattoCanoneAttivita`; colonne su `ReportClienteMese`.
- Gli importi dei singoli interventi non cambiano: il canone si applica a livello di report.
