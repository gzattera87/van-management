## Why

Per registrare un intervento servono liste da cui scegliere (attività, attrezzature,
mezzi) e, per calcolare gli importi, i prezzi: la tariffa oraria di ogni dipendente,
il costo orario o unitario di ogni attrezzatura o materiale, il costo al km dei
mezzi. Le gestisce solo l'amministratore; gli operatori vedono gli elenchi senza prezzi.

## What Changes

- **Dipendenti**: elenco, creazione, modifica, disattivazione da parte
  dell'Amministratore. Nuovi campi: `CostoOrario` (tariffa addebitata al cliente
  per un'ora di lavoro di quella persona, obbligatoria se RegistraOre) e
  `CostoInternoOrario` (facoltativo, costo aziendale, serve solo per la marginalità).
- **Tipi di attività** (tosatura prato, potatura siepi, potatura alberi, pulizia
  aiuole, irrigazione, semina, trattamenti, progettazione, sopralluogo...):
  nome, ordine, attivo e `TariffaOraria` facoltativa che, se valorizzata,
  sostituisce la tariffa del dipendente (es. progettazione a 60 €/h chiunque la faccia).
- **Attrezzature e materiali**: nome, `TipoCosto` Orario o Unitario, costo,
  unità di misura per gli unitari (pz, sacco, m³, viaggio...), attivo.
  Esempi: decespugliatore 5 €/h, cippatrice 25 €/h, conferimento verde 35 €/viaggio,
  terriccio 8 €/sacco.
- **Mezzi** (furgone, auto, camion con gru): nome, targa, costo al km, attivo.
- **Impostazioni costi**: costo al km predefinito, aliquota IVA (22%),
  arrotondamento delle durate (15 minuti), conteggio andata e ritorno (sì).
- Dati iniziali di esempio per tipi di attività e attrezzature, modificabili.
- Scheda "Anagrafiche" dell'Amministratore con le quattro liste.

## Capabilities

### New Capabilities

- `dipendenti`: gestione delle persone, tariffe e accesso.
- `tipi-attivita`: catalogo delle attività con tariffa opzionale.
- `attrezzature`: catalogo di attrezzature e materiali con costo orario o unitario.
- `mezzi`: veicoli aziendali con costo al km.
- `impostazioni-azienda`: parametri di calcolo.

### Modified Capabilities

Nessuna (le colonne aggiunte a `Dipendente` sono nuove).

## Impact

- Migration: colonne su `Dipendente` e `Azienda`; tabelle
  `TipoAttivita`, `Attrezzatura`, `Mezzo`.
- Endpoint sotto `/api/v1/aziende/{aziendaId}/admin/...` (con prezzi) e `/api/v1/aziende/{aziendaId}/cataloghi` (senza prezzi).
