## Why

Se registrare le ore richiede più di un minuto, a fine giornata non lo fa nessuno
e si torna ai fogli. Il lavoro di un giardiniere è molto ripetitivo: stessi
clienti ogni settimana, stesse attività, spesso in squadra sullo stesso furgone.
L'app deve sfruttare questa ripetitività per ridurre l'inserimento a pochi tocchi.

## What Changes

- **Cliente più vicino**: all'apertura del modulo l'app legge la posizione del
  telefono (solo sul dispositivo, mai inviata né salvata) e, se c'è un indirizzo
  cliente entro 300 m, lo propone già selezionato.
- **Clienti recenti** in cima alla ricerca (ultimi clienti del dipendente).
- **Ripeti l'ultima visita**: scelto l'indirizzo, un tocco precompila attività,
  durate, attrezzature e mezzo dell'ultima visita del dipendente in quel luogo.
- **Copia una giornata**: duplica tutti gli interventi di un giorno passato su oggi.
- **Chip** per durate (30', 1 h, 2 h, 4 h, 8 h), per le attività e le attrezzature
  più usate dal dipendente; stepper per le regolazioni fini.
- **Mezzo predefinito**: l'ultimo usato dal dipendente.
- **Lavoro di squadra**: chi registra l'intervento può indicare i colleghi presenti;
  ognuno riceve una **proposta** da confermare con un tocco (stesse attività e
  durate, senza mezzo né attrezzature, così trasferta e attrezzature non si
  duplicano). Ognuno resta l'unico autore dei propri interventi.
- **Bozza automatica**: il modulo in compilazione sopravvive alla chiusura dell'app.

## Capabilities

### New Capabilities

- `inserimento-rapido`: suggerimenti, precompilazioni, copia, chip, bozza.
- `lavoro-squadra`: proposte di intervento ai colleghi e loro conferma.

### Modified Capabilities

Nessuna.

## Impact

- Migration: tabella `PropostaIntervento`.
- `/cataloghi` aggiunge l'elenco dei colleghi (solo id e nome).
- Permesso di geolocalizzazione del browser, chiesto solo al primo uso.
