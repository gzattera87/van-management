## Goals / Non-Goals

**Goals**: sapere ogni lunedì chi sollecitare e chi pagare.

**Non-Goals**: collegamento con la banca, riconciliazione automatica, prima nota, registri IVA, pagamenti disposti dall'app.

## Decisions

### D1. Modello
`Scadenza` si estende con FatturaFornitoreId NULL, SerieId uuid NULL (scadenze ricorrenti), SollecitataIl date NULL, Note varchar(500). CHECK: al massimo
uno tra FatturaId e FatturaFornitoreId. SoggettoId diventa facoltativo.

`Pagamento`: Id, ScadenzaId, Data (non futura), Importo numeric(12,2) ≠ 0, Metodo (Bonifico 1, Contanti 2, Carta 3, Altro 4), Note, autore. Gli importi negativi
servono per i rimborsi.

`FatturaFornitore` (`IDiAzienda`): Id, FornitoreId, TipoDocumento varchar(4), Numero varchar(20), Data, Imponibile, Iva, Totale, ChiaveXml NULL, OrdineId NULL,
audit, autore. UNIQUE (AziendaId, FornitoreId, Numero, Data).

`Residuo = Importo − Σ pagamenti`. Aperta se il residuo è diverso da 0; scaduta se aperta e con data passata. Nulla di ciò si salva.

### D2. Note di credito
Una nota di credito emessa crea una scadenza d'incasso negativa collegata allo stesso cliente. "Compensa" registra due pagamenti opposti, sulla fattura e sulla
nota, nella stessa transazione. Lo stesso vale per quelle dei fornitori.

### D3. Lettura dell'XML (`LettoreFatturaPa`, puro)
- Accetta `.xml` e `.xml.p7m`; per il secondo si estrae il contenuto firmato con `SignedCms`, senza verificare la firma: l'ha già fatto lo SdI.
- Limite 5 MB. `XmlReader` con `DtdProcessing.Prohibit` e senza risolutore esterno, perché il file viene da terzi.
- La partita IVA del destinatario deve essere quella dell'azienda, altrimenti 400.
- Fornitore cercato per partita IVA; se manca, l'anteprima propone di crearlo con i dati del file.
- Scadenze da `DatiPagamento`; se assenti, una sola alla data della fattura.
- Più file insieme, fino a 50, anche in zip. Anteprima e conferma come nelle altre importazioni, ma i file validi si registrano anche se altri non lo sono:
  sono documenti indipendenti.

Le righe della fattura non generano carichi né costi: quelli nascono dagli arrivi. Dall'anteprima si può collegare un ordine, per confrontare i totali.

### D4. Ricorrenti
"Ripeti ogni mese, fino a" crea subito le singole scadenze, al massimo 60, con lo stesso `SerieId`. Si modifica una scadenza o tutte le successive non pagate.

### D5. Stipendi
Non entrano nello scadenzario, che l'Ufficio può leggere. `add-stipendi` ne aggiungerà il totale solo nella previsione dell'Amministratore.

### D6. Endpoint
Sotto `/api/v1/aziende/{aziendaId}/gestione`.

| Metodo | Path |
|---|---|
| GET, POST, PUT, DELETE | /scadenze?verso=&stato=&dal=&al= · /scadenze/{id} (PUT e DELETE solo per quelle libere) |
| POST, DELETE | /scadenze/{id}/pagamenti · /pagamenti/{id} |
| POST | /scadenze/compensa · /scadenze/{id}/sollecitata |
| GET | /scadenze/previsione?settimane=12 |
| GET, POST, DELETE | /fatture-fornitori · /fatture-fornitori/{id} |
| POST | /fatture-fornitori/importazione/anteprima · /conferma |

## Risks / Trade-offs

- La previsione parte da un saldo di cassa inserito a mano: se non si aggiorna, mostra solo l'andamento.
- Le fatture ricevute vanno scaricate dal portale: l'app ricorda l'ultima importazione.
