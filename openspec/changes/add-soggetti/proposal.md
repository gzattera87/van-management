## Why

Clienti, fornitori e potenziali sono spesso le stesse aziende viste da lati diversi. Tenerli in
tre elenchi separati porta a doppioni e a ribattere i dati quando un potenziale conferma.

## What Changes

- Anagrafica unica **Soggetto**, che può essere potenziale o cliente e, insieme, fornitore.
- Dati fiscali completi per la futura fattura elettronica, controllati al salvataggio.
- **Contatti** multipli e **diario** delle conversazioni, con data del prossimo contatto.
- **Codici e prezzi dei fornitori** sugli articoli, con fornitore preferito.
- Import da Excel di clienti e fornitori.

## Capabilities

### New Capabilities

- `soggetti`: clienti, fornitori, potenziali, contatti e importazione.
- `attivita-commerciali`: diario e prossimi contatti.
- `articoli-fornitori`: codici, prezzi e tempi di consegna.

## Impact

- Migration: `Soggetto`, `ContattoSoggetto`, `NotaSoggetto`, `ArticoloFornitore`.
- Si recuperano dal tag i validatori di partita IVA e codice fiscale e la ricerca senza accenti.
