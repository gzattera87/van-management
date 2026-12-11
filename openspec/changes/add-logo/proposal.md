# Proposal

## Why

Oggi l'intestazione dell'app mostra solo la ragione sociale dell'azienda corrente: l'app è multi-azienda e chi la
usa (o chi un domani la offrirà ad altre imprese) vuole riconoscere a colpo d'occhio la propria azienda con il suo
logo. Serve quindi poter caricare il logo dalle impostazioni e mostrarlo accanto al nome, senza perdere l'aspetto
attuale per chi non lo carica.

## What Changes

- Nuova sezione "Logo" nelle impostazioni dell'azienda (solo Amministratore): anteprima, "Carica logo" e
  "Rimuovi logo". Formati ammessi PNG, JPEG e WebP, al massimo 512 KB; l'app ridimensiona l'immagine prima
  dell'invio.
- Nuovi endpoint: caricamento e rimozione del logo sotto `/admin/impostazioni/logo`, lettura del logo per
  qualunque Dipendente attivo dell'azienda sotto `/aziende/{aziendaId}/logo`.
- `/api/v1/me` restituisce per ogni azienda la versione del logo (`logoVersione`, null se non caricato), così l'app
  sa se c'è un logo e quando è cambiato.
- L'intestazione dell'app mostra il logo dell'azienda corrente di fianco al nome (o di fianco al selettore, se
  l'utente appartiene a più aziende). Se il logo non è stato caricato, o non è disponibile, resta il logo attuale
  dell'app (l'icona green-sheets, `icons/icon.svg`).
- Il logo resta visibile anche offline, dopo che è stato scaricato almeno una volta.
- Nuova tabella `LoghiAzienda` (un logo per azienda) con la relativa migration EF Core.

Assunzioni registrate:
- "Logo attuale" = l'icona dell'app già presente in `frontend/public/icons/icon.svg`, oggi non mostrata
  nell'intestazione: diventa il segnaposto quando l'azienda non ha un logo.
- SVG non è ammesso (rischio di script incorporati); il logo nei PDF/Excel dei report resta fuori da questo change.

## Capabilities

### New Capabilities
<!-- nessuna -->

### Modified Capabilities
- `impostazioni-azienda`: si aggiunge la configurazione del logo dell'azienda (caricamento, sostituzione,
  rimozione, formati e dimensione ammessi, permessi e isolamento).
- `aziende`: l'intestazione dell'app mostra il logo dell'azienda corrente accanto al nome o al selettore, con il
  logo dell'app come segnaposto.

## Impact

- Backend: entità `LogoAzienda` in `Rapportini.Domain`, mapping e migration in `Rapportini.Infrastructure`,
  endpoint in `Funzionalita/Impostazioni.cs` e nuovo endpoint di lettura, `AziendaMe` in `Funzionalita/Me.cs`,
  route in `Program.cs`.
- Frontend: `core/modelli.ts` (`AziendaMe.logoVersione`), nuovo servizio/componente per il logo con cache locale,
  `pagine/impostazioni/impostazioni.page.ts` (sezione Logo), `pagine/shell/shell.page.ts` (intestazione).
- Test: xUnit + Testcontainers (endpoint, isolamento, permessi, migration), Vitest (componente, servizio,
  impostazioni, shell), Playwright (caricamento e visualizzazione).
- Nessuna dipendenza esterna nuova; nessuna modifica incompatibile alle API esistenti (campo aggiunto a `/me`).
