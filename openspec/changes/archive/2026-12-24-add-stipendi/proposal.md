## Why

Il costo orario usato nei consuntivi oggi è una stima inserita a mano. Registrando ogni mese quanto costa davvero una persona, l'app può dire se la stima regge
e ricordare cosa resta da pagare. I cedolini continua a farli il consulente.

## What Changes

- **Compensi mensili** per dipendente: netto, lordo, costo azienda, stato del pagamento.
- **Mensilità aggiuntive** e altri importi.
- **Costo orario effettivo**, confrontato con quello usato, con proposta di nuova decorrenza.
- **Totale degli stipendi** nella previsione di cassa, solo per l'Amministratore.

## Capabilities

### New Capabilities

- `stipendi`: compensi, pagamenti e costo orario effettivo.

## Impact

- Migration `Stipendi`: `CompensiMensili`.
- Tutto sotto `/admin`: né Ufficio né Operatori vedono questi dati.
