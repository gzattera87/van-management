## Why

Gli interventi si fanno presso un cliente, ma spesso in luoghi diversi: la villa
e la casa al mare dello stesso privato, i vari condomini di un amministratore,
le sedi di un'azienda. Ogni indirizzo ha una distanza diversa dalla sede e
quindi un costo di trasferta diverso. Calcolare la distanza una volta per tutte,
al salvataggio dell'indirizzo, evita conteggi a mano a fine mese.

## What Changes

- **Clienti**: tipo (Privato, Azienda, Condominio, Ente), nome o ragione sociale,
  dati fiscali (P.IVA, codice fiscale, codice SDI, PEC), contatti, note,
  flag `AddebitaTrasferta` (default sì) e attivo.
- **Indirizzi del cliente (1:n)**: etichetta, via e civico, CAP, comune, provincia,
  note di accesso (cancello, chiavi, cane), indirizzo predefinito, attivo.
- **Sede dell'azienda** nelle impostazioni: indirizzo da cui si calcolano le distanze.
- **Geocodifica e distanza automatica**: al salvataggio di un indirizzo il backend
  ne ricava le coordinate e la distanza stradale dalla sede (km, sola andata),
  con Google Maps Platform dietro l'interfaccia `IServizioGeografico`.
- **Distanza manuale**: l'amministratore può correggerla (es. strada privata non
  mappata); una distanza manuale non viene più sovrascritta.
- **Ricalcolo** delle distanze di tutti gli indirizzi quando cambia la sede.
- Gli operatori vedono clienti e indirizzi attivi con le note di accesso, senza
  dati fiscali né distanze; possono **suggerire** un nuovo cliente/indirizzo
  dall'inserimento (stato "Da verificare" per l'amministratore).

## Capabilities

### New Capabilities

- `clienti`: anagrafica clienti e indirizzi, visibilità per ruolo, suggerimenti degli operatori.
- `distanze`: sede, geocodifica, calcolo e correzione delle distanze.

### Modified Capabilities

- `impostazioni-azienda`: aggiunta della sede.

## Impact

- Migration: tabelle `Cliente`, `IndirizzoCliente`; colonne sede su `Azienda`.
- Servizio esterno: Google Maps Platform (Geocoding API, Routes API) sul progetto
  GCP già esistente, chiave API ristretta e quote giornaliere.
- Segreto: `Google__MapsApiKey` in Secret Manager.
