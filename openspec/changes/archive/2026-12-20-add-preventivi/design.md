## Goals / Non-Goals

**Goals**: scrivere un preventivo da tastiera, senza finestre per ogni riga; totali sempre del server.

**Non-Goals**: invio email dall'app, firma elettronica, approvazione online, ordine e commessa.

## Decisions

### D1. Modello

`Numeratore`: AziendaId, TipoDocumento smallint, Anno smallint, Ultimo int; PK (AziendaId,
TipoDocumento, Anno). Si incrementa con `UPDATE ... RETURNING` nella transazione di creazione.

`Preventivo`
| Colonna | Tipo | Note |
|---|---|---|
| Id, AziendaId | int | |
| Anno, Numero, Revisione | smallint, int, smallint | UNIQUE (AziendaId, Anno, Numero, Revisione) |
| Stato | smallint | Bozza 1, Inviato 2, Accettato 3, Rifiutato 4, Superato 5 |
| Rapido | bool | senza sezioni nell'editor e nel PDF |
| SoggettoId | int | NOT NULL |
| VeicoloId | int | NULL |
| Oggetto | varchar(200) | NOT NULL |
| Data, ValidoFino | date | |
| ScontoPercento | numeric(5,2) | 0..100 |
| CondizioniPagamento, Note | varchar(2000) | nel PDF |
| NoteInterne | varchar(2000) | mai nel PDF |
| Imponibile, Iva, Totale, CostoTotale | numeric(12,2) | calcolati |
| CostoParziale | bool | almeno una riga senza costo |
| InviatoIl, DecisoIl, MotivoRifiuto | | |
| ChiavePdf | varchar(200) | percorso in archivio |
| audit, xmin | | |

`SezionePreventivo`: PreventivoId, Titolo, Facoltativa, Selezionata, Ordine. Un preventivo rapido
ha una sola sezione senza titolo.

`RigaPreventivo`: SezioneId, Tipo (Articolo 1, Manodopera 2, Libera 3, Nota 4), ArticoloId NULL,
DistintaBaseId NULL, TipoLavorazioneId NULL, Descrizione varchar(2000), UnitaMisura varchar(15),
Quantita numeric(10,3), PrezzoUnitario numeric(12,2), CostoUnitario numeric(12,4) NULL,
ScontoPercento, AliquotaIvaId, PercentualeIva, NaturaIva, MostraComponenti bool, Importo
numeric(12,2), Ordine.

Alla scelta dell'articolo si copiano descrizione, sigla, prezzo, costo e aliquota. Per un Assieme
con distinta attiva si salva `DistintaBaseId` e il costo è quello calcolato.
"Scaduto" non è uno stato salvato: è Inviato con `ValidoFino` passato.

### D2. Formule (`CalcolatorePreventivo`, puro)
Contano le sezioni non facoltative e le facoltative selezionate.
```
importo riga     = arrotonda(quantita × prezzoUnitario × (1 − scontoRiga / 100))
lordo per aliq.  = Σ importi con quell'aliquota
imponibile aliq. = arrotonda(lordo × (1 − scontoFinale / 100))
iva aliq.        = arrotonda(imponibile × percentuale / 100)
totale           = Σ imponibili + Σ iva
margine          = Σ imponibili − costoTotale
```
Esempio: 1.000,00 al 22% e 200,00 al 10%, sconto finale 5%. Imponibili 950,00 e 190,00, IVA
209,00 e 19,00, totale **1.368,00**.

### D3. Stati
Bozza → Inviato → Accettato | Rifiutato. Da Inviato o Rifiutato si crea una revisione: nuova
Bozza con `Revisione + 1`; la precedente diventa Superato quando la nuova è inviata. Accettato è
definitivo: le aggiunte successive saranno varianti di commessa. Un preventivo rapido può passare
da Bozza ad Accettato senza invio. Una bozza si può eliminare; i numeri saltati sono ammessi.

### D4. Salvataggio
PUT dell'intero documento in bozza, con `xmin` nella richiesta: se un'altra persona ha salvato nel
frattempo → 409. L'editor salva 2 secondi dopo l'ultima modifica e mostra i totali del server.

### D5. PDF
Generato all'invio e salvato in `documenti/{aziendaId}/preventivi/`, poi sempre riletto da lì. In
bozza si genera un'anteprima con la scritta BOZZA. Lo scarico passa da un URL firmato valido 5 minuti.

`IGeneratorePdf` isola la libreria. QuestPDF è gratuito solo sotto 1 milione di dollari di
fatturato annuo: se Mattia lo supera, si implementa con MigraDoc prima di questa change.

L'invio al cliente resta a mano: "Scarica PDF" e "Scrivi email", che apre il programma di posta
con oggetto e testo pronti.

### D6. Editor
Ultima riga sempre vuota: si scrive, si sceglie, Invio passa a quantità, prezzo, sconto e poi alla
riga nuova. Ctrl+Invio aggiunge una sezione. Riordino con trascinamento e Alt+frecce.

### D7. Endpoint
| Metodo | Path |
|---|---|
| GET, POST | /gestione/preventivi |
| GET, PUT, DELETE | /gestione/preventivi/{id} |
| POST | /gestione/preventivi/{id}/invia · /accetta · /rifiuta · /revisione · /duplica |
| GET | /gestione/preventivi/{id}/pdf |

`accetta` riceve `{ data, sezioniSelezionate: [] }`.

## Risks / Trade-offs

- Un costo mancante renderebbe il margine troppo ottimista: con `CostoParziale` l'app mostra
  "margine non affidabile" invece del valore.
- Salvataggio automatico e Neon sospeso: la prima richiesta può richiedere qualche secondo;
  l'editor indica lo stato del salvataggio e non perde le modifiche in corso.
