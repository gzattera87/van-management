## Why

Senza le ore non si conosce il costo vero di una commessa e il prospetto per il consulente si compila a mano. green-sheets
ha già registrazione, assenze, chiusura del mese, prospetto e lavoro senza rete: qui si agganciano a commesse e fasi,
togliendo tutto ciò che riguardava tariffe, trasferte e indirizzi.

## What Changes

- **Registrazione delle ore** su commessa e fase, oppure su attività interne (pulizia, magazzino).
- **Assenze**: ferie, permessi, malattia, infortunio, altro.
- **Mese** con stati Aperto, InVerifica e Chiuso, anomalie e registro delle transizioni.
- **Costo orario congelato** alla chiusura del mese.
- **Prospetto ore** in Excel per il consulente, senza importi.
- **Senza rete**: consultazione e coda di invio dall'area Officina.

## Capabilities

### New Capabilities

- `registrazione-ore`, `assenze`, `periodi`, `prospetto-ore`, `offline`.

## Impact

- Migration `Ore`: `RegistrazioniOre`, `Assenze`, `PeriodiMensili`, `RegistriPeriodo`.
- Dal tag `origine-green-sheets` si recuperano `Assenze.cs`, `Periodi.cs`, `VerificaMese.cs`, `ProspettoOre.cs`,
  `FestivitaItaliane.cs`, i servizi `coda`, `db-locale`, `sincronizzazione` e la dipendenza `idb`.
- `Interventi.cs` non si recupera: il nuovo modello è più semplice e si riscrive.
- **Da questa change conviene invitare gli Operatori.**
