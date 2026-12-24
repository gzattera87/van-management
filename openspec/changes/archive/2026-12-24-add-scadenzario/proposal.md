## Why

Le fatture emesse creano già le scadenze d'incasso, ma nessuno sa se sono state pagate. Dall'altra parte, le fatture dei fornitori arrivano sul portale e
vanno ricordate. Serve una sola pagina con chi deve pagare, chi va pagato e quanto resta in cassa nelle prossime settimane.

## What Changes

- **Incassi e pagamenti**, anche parziali, sulle scadenze.
- **Fatture dei fornitori**, importate dall'XML scaricato dal portale o inserite a mano.
- **Scadenze libere** e ricorrenti: affitto, rate, assicurazioni.
- **Solleciti** con testo pronto.
- **Previsione** degli incassi e dei pagamenti per settimana.

## Capabilities

### New Capabilities

- `scadenzario`: scadenze, incassi, pagamenti, solleciti, previsione.
- `fatture-fornitori`: importazione e registrazione.

## Impact

- Migration `Scadenzario`: `Pagamenti`, `FattureFornitore`; nuove colonne di `Scadenze`.
- Riusa la tabella `Scadenze` creata da `add-fatturazione`.
