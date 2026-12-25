## Context

Fonti, lette a dicembre 2026:
- [Nota del Ministero 14931 del 14 maggio 2026](https://cosmilano.it/wp-content/uploads/2026/06/Nota-MIT-14931-del-14.5.2026-su-autocaravan.pdf)
- [Circolare 29678 del 1 ottobre 2026](https://www.mit.gov.it/nfsmitgov/files/media/normativa/2026-11/Circolare%20protocollo%2029678%20del%2001102026.pdf)
- [Guida di settore sulle tre strade](https://destinazionecamper.com/blogs/guide-camperizzazione-furgone/guida-camperizzazione-omologata-o-amovibile),
  fonte non ufficiale

## Goals / Non-Goals

**Goals**: sapere in ogni momento cosa manca per il collaudo.

**Non-Goals**: compilazione automatica di relazioni e moduli, invio alla Motorizzazione, giudizio di conformità, calcolo della ripartizione sugli assi.

## Decisions

### D1. Modello
`ModelloFascicolo` (`IDiAzienda`): Id, Nome varchar(60), Descrizione, Attivo. `VoceModello`: ModelloId, Titolo varchar(150), Descrizione varchar(500), Obbligatoria bool,
Riferimento varchar(150), Ordine.

`Fascicolo` (`IDiAzienda`): Id, CommessaId UNIQUE, NomeModello, DataCollaudo NULL, Esito (Superato 1, DaIntegrare 2, Respinto 3) NULL, Protocollo varchar(60), RiservaKg int NULL,
Note, audit, autore, xmin. `VoceFascicolo`: copia della voce, più Stato (DaFare 1, Richiesta 2, Presente 3, NonApplicabile 4), ResponsabileId NULL, EntroIl NULL, Note.
Cambiare un modello non tocca i fascicoli esistenti.

`AllegatoFascicolo`: VoceId, NomeFile varchar(150), ChiaveFile, TipoContenuto, Byte, autore. PDF, JPEG, PNG, WebP fino a 10 MB, riconosciuti dal contenuto. Percorso
`fascicoli/{aziendaId}/{commessaId}/`, lettura con URL firmati. Anche una foto della commessa può essere collegata a una voce, senza copiarla.

### D2. Modelli iniziali
Creati per ogni azienda come bozza da rivedere, con la dicitura "Da confermare con il tecnico".

| Voce | Autocaravan (M1) | Uso speciale abitazione | Allestimento amovibile |
|---|---|---|---|
| Relazione tecnica con disegni e schemi | obbligatoria | obbligatoria | |
| Nulla osta del costruttore del veicolo, o relazione sostitutiva | obbligatoria | obbligatoria | |
| Dichiarazione di conformità alle norme UNI EN 1645-1 e seguenti | obbligatoria | obbligatoria | |
| Impianto elettrico: dichiarazione secondo CEI 64-8, sezione 721 | obbligatoria | obbligatoria | facoltativa |
| Impianto gas: attestazione secondo UNI EN 1949 | se presente | se presente | se presente |
| Dotazioni minime: sedili, tavolo, cuccette, cucina, armadi | obbligatoria | | |
| Documentazione del vano servizi igienici | | obbligatoria | |
| Dichiarazione dei lavori eseguiti | obbligatoria | obbligatoria | facoltativa |
| Carta di circolazione e foto del telaio | obbligatoria | obbligatoria | obbligatoria |
| Documenti dell'intestatario | obbligatoria | obbligatoria | |
| Pesata del veicolo finito | obbligatoria | obbligatoria | facoltativa |

Le ultime quattro righe derivano dalla prassi e dalla fonte non ufficiale.

### D3. Peso (`CalcolatorePeso`, puro)
```
peso allestimento = Σ quantità × PesoKg      prelevato netto per gli articoli a magazzino, previsto per gli altri
riserva proposta  = (posti − 1) × 75 + posti × 10 + lunghezza in metri × 10
portata residua   = MassaMassima − MassaInOrdineDiMarcia − riserva − peso allestimento
```
Finché la commessa non è Completata si usa il previsto, se maggiore del prelevato. La massa in ordine di marcia comprende già il conducente, per questo i posti contano meno
uno. Esempio: 3.500 kg, 2.100 in ordine di marcia, 4 posti, 6 m: riserva 325 kg; allestimento 620 kg; portata residua **455 kg**.

La riserva si può correggere. Il calcolo è una stima di controllo e l'app lo scrive: vale la pesata. I componenti senza peso sono elencati e rendono il risultato parziale.

### D4. Legame con la commessa
Passare a Consegnata con voci obbligatorie DaFare o Richieste chiede conferma, non blocca: la consegna può precedere la pratica. Le voci Presente non richiedono sempre un
allegato, perché alcuni documenti restano in originale.

### D5. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`.

| Metodo | Path |
|---|---|
| GET, POST, PUT, DELETE | /admin/modelli-fascicolo (lettura anche da /gestione) |
| GET, POST, PUT | /gestione/commesse/{id}/fascicolo |
| PUT | /gestione/commesse/{id}/fascicolo/voci/{voceId} |
| POST, DELETE | /gestione/commesse/{id}/fascicolo/voci/{voceId}/allegati |
| GET | /gestione/commesse/{id}/fascicolo/zip |
| GET | /gestione/commesse/{id}/peso |
| GET | /gestione/fascicoli/incompleti |

Lo zip si genera in streaming, per non superare la memoria di Cloud Run.

### D6. Precisazioni emerse in implementazione
- `ModelloFascicolo.ConfermatoIl` (data) registra la conferma; `Fascicolo.ModelloId` serve a mostrare l'avviso finché il modello non è confermato. Un modello usato si disattiva invece di cancellarsi.
- `AllegatoFascicolo.FotoId` collega la foto senza copiare il file; eliminata la foto, cade il collegamento.
- Endpoint in più: POST `…/fascicolo/voci` (voce aggiunta a mano), GET `…/allegati/{id}/file` (archivio locale), GET `/gestione/preventivi/{id}/peso`.
- Per una variante non accettata il peso è quello della commessa più la variante.
- "Incompleti": voci obbligatorie mancanti senza esito, oppure esito Da integrare o Respinto; escluse le commesse annullate.

## Stato delle verifiche al 24 dicembre 2026
- Modelli (D2): **non ancora rivisti** con il tecnico delle pratiche.
- Circolari successive a ottobre 2026: nessuna trovata con la ricerca web, ma la verifica non è conclusiva, perché la ricerca normativa su mit.gov.it richiede un CAPTCHA. Da controllare a mano.

## Risks / Trade-offs

- Un modello sbagliato dà falsa sicurezza: finché non è confermato, l'app mostra l'avviso in ogni fascicolo che lo usa.
- I documenti dell'intestatario sono dati personali: accesso solo alla Gestione, eliminabili dopo il collaudo.
