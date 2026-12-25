# Design

## Context

Vedi proposal.md - Why. Il link `mailto:` è costruito in `preventivo-azioni.component.ts`. All'invio (e all'accettazione senza invio) il PDF è conservato in archivio (`Preventivo.ChiavePdf`). "Invia" cambia lo stato del preventivo e non spedisce email: resta così.

## Goals / Non-Goals

**Goals:** spedire il preventivo dall'app, dalla casella dell'azienda.

**Non-Goals:** email di fatture e scadenzario; OAuth2 per Gmail o Microsoft 365; code e tentativi automatici; conferme di lettura o consegna; modelli di testo configurabili; allegati aggiuntivi.

## Decisions

### D1. SMTP con MailKit
Invio sincrono nella richiesta, timeout 30 s. TLS obbligatorio (587 STARTTLS o 465). `System.Net.Mail.SmtpClient` è sconsigliato da Microsoft; un servizio di invio esterno richiede dominio e account in più.

### D2. Provider
| Provider | Valori proposti | Note |
|---|---|---|
| Gmail | smtp.gmail.com : 587 | serve una "password per le app" (richiede la verifica in due passaggi) |
| Microsoft365 | smtp.office365.com : 587 | SMTP con password: vedi Risks |

Server e porta si precompilano e restano modificabili; la porta può essere solo 587 o 465.

### D3. Password cifrata
AES-GCM con chiave di 32 byte in `Posta:ChiaveCifratura` (in locale user-secrets, online segreto `van-management-chiave-posta`). La password non è mai restituita dall'API né scritta nei log. Se cambiano server, porta o utente va reinserita, così non si può spedire la password salvata a un altro server.

### D4. Database

`ImpostazioniPosta` (una per azienda, `IDiAzienda`):

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | NOT NULL, FK Azienda, UNIQUE |
| Provider | smallint | NOT NULL |
| Server | varchar(120) | NOT NULL |
| Porta | int | NOT NULL, CHECK (587, 465) |
| Utente | varchar(254) | NOT NULL |
| PasswordCifrata | bytea | NOT NULL |
| Mittente | varchar(254) | NOT NULL |
| NomeMittente | varchar(120) | NULL |
| Ccn | varchar(254) | NULL, un solo indirizzo |
| CreatoIl, ModificatoIl, CreatoDaId, ModificatoDaId | | come da convenzioni |

`InvioPreventivo` (riga figlia di `Preventivo`, senza `AziendaId`; non si modifica né si cancella):

| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| PreventivoId | int | NOT NULL, FK Preventivo, indice |
| Destinatario | varchar(254) | NOT NULL |
| Oggetto | varchar(300) | NOT NULL |
| CreatoIl, ModificatoIl, CreatoDaId, ModificatoDaId | | CreatoIl è il momento dell'invio |

### D5. Endpoint

Sotto `/api/v1/aziende/{aziendaId}`:

| Metodo | Path | Request | Response |
|---|---|---|---|
| GET | /admin/impostazioni/posta | – | `{ provider, server, porta, utente, mittente, nomeMittente, ccn, passwordImpostata }` o 204 |
| PUT | /admin/impostazioni/posta | gli stessi campi, `password` facoltativa | come GET |
| POST | /admin/impostazioni/posta/prova | – | 204; spedisce all'email di chi la chiede |
| GET | /gestione/preventivi/{id}/email | – | `{ destinatario, oggetto, testo, allegato, postaConfigurata }` |
| POST | /gestione/preventivi/{id}/email | `{ destinatario, oggetto, testo }` | 200 `{ id, inviatoIl, destinatario, oggetto, inviatoDa }` |

La scheda del preventivo aggiunge `invii: [...]`, dal più recente.

Errori: 400 (campi non validi), 404 (inesistente, di altra azienda, PDF mancante), 409 (bozza, posta non configurata, chiave di cifratura mancante), 502 (il server di posta rifiuta o non risponde: messaggio leggibile, nessun invio registrato), 403 (ruolo).

Testo proposto: oggetto `Preventivo {etichetta} – {oggetto}`; corpo `Buongiorno,\n\nin allegato il preventivo {etichetta} per: {oggetto}.\n\nCordiali saluti`. Destinatario: email del cliente, se valida. Il CCN si aggiunge nel backend.

### D6. Frontend
Impostazioni: sezione "Posta". Preventivo: "Scrivi email" apre la finestra di invio; se la posta non è configurata lo dice e indica dove farlo. L'elenco degli invii sta nella scheda. L'avviso dopo "Invia" cita "Scrivi email".

## Risks / Trade-offs

- [Microsoft 365: l'SMTP con password è disattivato per default dalla fine di dicembre 2026 per i tenant esistenti (l'amministratore può riattivarlo), non è disponibile per i tenant nuovi, e la rimozione definitiva sarà annunciata nel 2027. Fonte: blog del team Exchange, "SMTP AUTH Basic Authentication Will Be Disabled by Default Soon"] → l'opzione 365 è provvisoria; per usarla stabilmente servirà una change con OAuth2.
- [Invio riuscito ma salvataggio dello storico fallito] → accettato; il CCN conserva la copia.
- [Doppio clic o rete lenta] → pulsante disattivato durante l'invio.
- [Segreto mancante al deploy] → il segreto va creato prima del merge, o il deploy fallisce.
- [Gmail limita gli invii giornalieri] → volumi attesi molto bassi.
