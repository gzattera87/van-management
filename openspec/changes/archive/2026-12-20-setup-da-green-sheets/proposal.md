## Why

Odoo costa troppo per quello che serve a Mattia. green-sheets ha già accesso, ruoli,
dipendenti, inviti, import Excel e deploy funzionanti sullo stesso stack: partire da una
copia evita di riscriverli. Prima di aggiungere i moduli nuovi va però tolto ciò che
riguarda solo la cura del verde, altrimenti resterebbe codice morto in un'app diversa.

## What Changes

- Nuovo repository da green-sheets, con la storia e il tag `origine-green-sheets`.
- Rinomina da `Rapportini` ad `Allestimenti`; nuovo progetto Firebase/GCP e nuovo database Neon.
- **Rimozione** di ciò che non serve: distanze e servizio geografico, mezzi, trasferte, canoni.
- **Rimozione temporanea** di ciò che tornerà adattato dal tag: clienti, attività, attrezzature
  (Rilascio 1); interventi, assenze, periodi, pianificazione, offline, promemoria (Rilascio 2).
- **Nuovo ruolo Ufficio**, tra Amministratore e Operatore.
- **Costo orario con decorrenza**: il dipendente ha solo il costo aziendale, non più la tariffa
  al cliente, che passa ai tipi di lavorazione (change `add-articoli`).
- Navigazione a due aree: Gestione con menu laterale, Officina con schede.
- Elenco riutilizzabile per l'ufficio, con ricerca, ordinamento e paginazione dal server.
- **Backup notturno** del database su Cloudflare R2.

## Capabilities

### New Capabilities

- `ruoli-permessi`: tre ruoli, navigazione per area, riservatezza degli importi.
- `dipendenti`: anagrafica e costo orario con decorrenza.
- `impostazioni-azienda`: dati fiscali, parametri e logo.
- `unita-misura`: anagrafica delle unità.
- `import-excel`: motore di importazione, indipendente dall'anagrafica.
- `elenchi-gestione`: comportamento comune degli elenchi.
- `backup`: copia notturna e ripristino.

### Modified Capabilities

- `autenticazione`: pagina iniziale in base al ruolo.

## Impact

- `openspec/specs/` parte con quattro capability di green-sheets ancora valide:
  `autenticazione`, `aziende`, `inviti-dipendenti`, `sblocco-biometrico`.
- Le migration di green-sheets si eliminano: si riparte da una sola migration `Iniziale`.
- Nuovi segreti: credenziali R2. Nessun dato da migrare.
- Nel Rilascio 1 l'area Officina è vuota: conviene invitare gli operatori solo dal Rilascio 2.
