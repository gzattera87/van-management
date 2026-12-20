## Why

Un preventivo accettato oggi si ferma lì. Serve un posto dove seguire il lavoro sul veicolo: cosa
si è promesso, quali fasi restano, cosa è stato aggiunto strada facendo. La commessa è anche il
punto a cui si agganciano fatture, ore, materiali e pianificazione delle change successive.

## What Changes

- **Commessa di Allestimento**, aperta da un preventivo accettato, con il budget congelato.
- **Commessa di Intervento** per le piccole manutenzioni, apribile anche senza preventivo.
- **Fasi di lavoro** ricavate da distinte e righe di manodopera, modificabili.
- **Varianti**: un preventivo legato alla commessa; accettato, aggiorna budget e fasi.
- **Conferma d'ordine** in PDF con il piano degli acconti.
- **Foto** all'arrivo, in lavorazione e alla consegna, ridimensionate sul dispositivo.
- **Area Officina**: la prima schermata vera per gli Operatori, con lavori, fasi e foto.

## Capabilities

### New Capabilities

- `commesse`: apertura, stati, budget, fasi, piano degli acconti, conferma d'ordine.
- `foto-commessa`: raccolta e consultazione delle foto.
- `lavori-officina`: commesse e fasi viste dagli Operatori.

### Modified Capabilities

- `preventivi`: preventivi di variante.

## Impact

- Migration `Commesse`: `Commesse`, `VociBudget`, `FasiCommessa`, `RateCommessa`, `FotoCommesse`;
  colonna `Preventivi.CommessaId`.
- Si estendono `TipoDocumento`, `IVerificaUtilizzo`, `IGeneratorePdf` e il menu di `ShellPage`.
- La scheda Officina `info` lascia il posto a `lavori`.
