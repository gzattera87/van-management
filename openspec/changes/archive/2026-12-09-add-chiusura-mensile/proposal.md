## Why

È il motivo per cui l'app esiste: a fine mese il titolare deve sapere, cliente per
cliente, quali lavori sono stati fatti, da chi, con quali attrezzature, quanti km,
e quanto fatturare. Serve un percorso guidato: bloccare le modifiche degli
operatori, sistemare le anomalie, ricalcolare con i prezzi giusti, chiudere il mese
e ottenere i report da allegare alle fatture.

## What Changes

- **Stato del mese**: Aperto → In verifica (gli operatori non modificano più,
  l'amministratore sì) → Chiuso (nessuno modifica). Riapertura con motivo, registrata.
- **Controlli del mese** con elenco di anomalie cliccabili: giorni lavorativi senza
  ore, interventi con distanza mancante, possibili trasferte doppie (stesso mezzo,
  stesso indirizzo, stesso giorno), proposte di squadra non confermate, giornate
  oltre 10 ore, clienti da verificare, prezzi applicati diversi dal listino attuale.
- **Ricalcolo** di tutti gli interventi del mese con i prezzi e le distanze attuali,
  con anteprima della differenza prima di applicarlo.
- **Chiusura**: salva per ogni cliente i totali del mese (ore, manodopera,
  attrezzature, trasferte, imponibile, IVA, totale). Bloccata se ci sono clienti
  da verificare.
- **Report per cliente**: dettaglio per indirizzo e data con persone, attività,
  durate, attrezzature, trasferte e importi; riepilogo per attività e per persona;
  totali. PDF in due formati: **dettagliato** (allegato alla fattura) e
  **sintetico** (solo ore e importi per attività). Condivisione dal telefono.
- **Export Excel** del mese: foglio riepilogo per cliente e foglio con tutte le righe,
  per il commercialista o per l'import nel gestionale di fatturazione.
- **Stato di fatturazione** per cliente e mese: Da fatturare / Fatturato (numero e
  data fattura) / Non da fatturare, con avviso se il totale cambia dopo la fattura.
- Scheda **"Mese"** dell'Amministratore che guida questi passi.

## Capabilities

### New Capabilities

- `periodi`: stati del mese, transizioni, regole di modifica.
- `verifica-mese`: anomalie e ricalcolo.
- `report-clienti`: report per cliente, PDF, export Excel.
- `fatturazione`: stato di fatturazione per cliente e mese.

### Modified Capabilities

- `interventi`: le regole di modifica dipendono dallo stato del mese (implementazione di `IStatoPeriodo`).

## Impact

- Migration: tabelle `PeriodoMensile`, `RegistroPeriodo`, `ReportClienteMese`.
- Librerie: QuestPDF (licenza Community: verificarne i requisiti), ClosedXML.
- Non si emettono fatture elettroniche: l'app prepara i dati, la fattura resta nel
  gestionale/portale usato oggi.
