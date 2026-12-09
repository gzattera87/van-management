## Why

Le ore registrate per i clienti servono anche per le buste paga, ma al
consulente del lavoro servono pure le giornate non lavorate: ferie, permessi,
malattia e, per chi lavora all'aperto, i giorni di **maltempo**. Oggi questi dati
viaggiano su un altro foglio. Registrandoli nell'app, la verifica del mese smette
di segnalare come "giorno senza ore" chi era in ferie, e a fine mese esce anche il
prospetto per le paghe.

## What Changes

- **Assenze**: il dipendente registra per sé (l'amministratore per chiunque) una
  giornata o delle ore di Ferie, Permesso, Malattia, Maltempo, Infortunio, Altro,
  con nota facoltativa. Stesse regole di modificabilità degli interventi.
- La scheda Oggi mostra l'assenza della giornata; lo Storico la evidenzia nel calendario.
- L'anomalia GiornoSenzaOre non scatta nei giorni coperti da un'assenza a giornata intera.
- **Prospetto ore del mese per dipendente**: per ogni giorno ore lavorate (dagli
  interventi) e ore di assenza per tipo, con totali; export Excel per il consulente.

## Capabilities

### New Capabilities
- `assenze`: registrazione delle assenze.
- `prospetto-ore`: prospetto mensile per dipendente ed export.

### Modified Capabilities
- `verifica-mese`: GiornoSenzaOre tiene conto delle assenze.

## Impact
- Migration: tabella `Assenza`.
- Nessun dato economico coinvolto: il prospetto contiene solo ore.
