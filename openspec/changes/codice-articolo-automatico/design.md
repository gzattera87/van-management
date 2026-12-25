## Context

- `Articolo.Codice` (30 caratteri) è obbligatorio, scritto dall'utente, unico per azienda senza distinzione di maiuscole
  anche tra i disattivati (`UX_Articoli_Codice`). `CategoriaId` è facoltativa.
- `CategoriaArticolo` ha nome, superiore (due livelli), ordine, attivo. Si crea dall'app, dall'importazione delle categorie
  e da quella degli articoli, che oggi crea le mancanti (`CategorieImportate.AssicuraAsync`).
- `Numeratori` conta per azienda, tipo di documento e anno: non adatto a un conteggio per categoria senza anno.
- `MotoreImportazione.Stati` valida un elemento alla volta; in conferma gli elementi arrivano dal client e `Costruisci` non
  viene chiamato.

## Goals / Non-Goals

**Goals:** codice assegnato solo dal server, senza doppioni anche con creazioni contemporanee; prefisso obbligatorio e unico;
nessun codice esistente cambia; chi codifica un articolo vede subito quelli dal nome simile.

**Non-Goals:** ricodificare gli articoli esistenti; scegliere il numero di partenza; azzeramento annuale; codici diversi per
tipo di articolo; aggiornare articoli esistenti dall'importazione; riconoscere i doppioni nell'importazione; unire articoli doppi.

## Decisions

### D1. Dati

`CategorieArticolo`:

| Colonna | Tipo | Vincoli |
|---|---|---|
| Prefisso | varchar(6) | NOT NULL, `CK_CategorieArticolo_Prefisso`: `"Prefisso" ~ '^[A-Z]{1,6}$'` |
| UltimoNumero | bigint | NOT NULL, default 0, `CK_CategorieArticolo_UltimoNumero`: tra 0 e 9999999999 |

- Indice `UX_CategorieArticolo_Prefisso` UNIQUE (`AziendaId`, `Prefisso`), **anche per le disattivate**: riattivandole il
  prefisso non deve essere già di un'altra.
- `bigint` perché 10 cifre superano `int`.
- `Articoli.CategoriaId` resta annullabile per gli articoli esistenti senza categoria; l'obbligo sta nel validatore.

### D2. Formato

```
codice = prefisso + numero.ToString("D10", InvariantCulture)     // "ELETTR" + 1 → "ELETTR0000000001"
```

Nessun separatore (deciso con l'utente), al massimo 16 caratteri. Il prefisso ha solo lettere e il numero sempre 10 cifre, quindi prefissi diversi
non possono dare lo stesso codice (`AB` e `ABC` compresi). Il prefisso si salva maiuscolo e senza spazi esterni; accenti,
cifre e simboli sono rifiutati, non corretti. La funzione sta in `Allestimenti.Domain` (`CodiceArticolo.Componi`).

### D3. Quale prefisso

Quello della categoria indicata sull'articolo: se è una sottocategoria, il suo, non quello della superiore. Ogni
sottocategoria ha quindi il proprio prefisso e il proprio numeratore. Alternativa scartata: prefisso solo sul primo livello,
che è ambiguo se una categoria cambia superiore.

### D4. Assegnazione

`CodiciArticolo.AssegnaAsync(db, aziendaId, categoriaId, quanti, ct)`, solo dentro una transazione come
`ProssimoNumeroAsync`:

```sql
UPDATE "CategorieArticolo" SET "UltimoNumero" = "UltimoNumero" + @quanti
WHERE "AziendaId" = @azienda AND "Id" = @categoria AND "UltimoNumero" + @quanti <= 9999999999
RETURNING "Prefisso", "UltimoNumero";
```

- L'UPDATE blocca la riga fino al commit: due creazioni contemporanee ricevono numeri diversi. Se la transazione si annulla,
  il numero non è consumato.
- Nessuna riga: numeratore esaurito, 409.
- I codici che esistono già (scritti a mano prima di questa change) si saltano e si chiedono altri numeri. L'indice
  `UX_Articoli_Codice` resta la garanzia finale.
- La creazione valida tutto **prima** di assegnare il codice, in un'unica transazione con il salvataggio.
- L'importazione chiede i numeri in blocco per categoria, bloccando le categorie in ordine di Id per evitare stalli, e li
  distribuisce nell'ordine delle righe del file.
- I numeri non si riusano: dopo l'eliminazione di un articolo può restare un buco.

Alternativa scartata: `MAX(codice) + 1`, che riusa i numeri eliminati e non regge la concorrenza.

### D5. Quando il codice cambia: mai

In modifica il codice resta quello, anche se cambia la categoria: è già su documenti, etichette e ordini. Il prefisso della
categoria si può cambiare solo con `UltimoNumero = 0`, altrimenti 409 (deciso con l'utente). La modifica del prefisso blocca la riga
(`SELECT ... FOR UPDATE`) prima del controllo, così non si incrocia con una creazione.

### D6. API

| Metodo e rotta (sotto `/api/v1/aziende/{aziendaId}/gestione`) | Cambia |
|---|---|
| POST `/articoli` | senza `codice`; `categoriaId` obbligatorio (400); risponde 201 con il `codice` assegnato |
| PUT `/articoli/{id}` | senza `codice`; `categoriaId` non si può togliere se c'era (400) |
| GET `/articoli/simili?descrizione=` | nuova (D11): elenco di `{id, codice, descrizione, categoria, prezzoListino, attivo}`, al massimo 10 |
| POST, PUT `/categorie-articolo` | `prefisso` obbligatorio (400 se manca o non valido, 409 se duplicato o già usato in codici) |
| GET `/categorie-articolo`, `/{id}` | aggiunge `prefisso` e `prefissoModificabile` (`UltimoNumero = 0`) |

Un `codice` inviato lo stesso è ignorato, come ogni campo non previsto. I messaggi 409 distinguono nome duplicato, prefisso
duplicato e prefisso già usato; quello del prefisso duplicato dice quale categoria lo usa. `SalvaOConflittoAsync` riceve un
solo messaggio: per la scrittura concorrente va distinto il vincolo violato (`PostgresException.ConstraintName`).

### D7. Categorie esistenti

La migration aggiunge `Prefisso` annullabile, lo valorizza, poi mette NOT NULL, controllo e indice. Per ogni azienda, in
ordine di Id:

1. nome senza accenti, maiuscolo, solo lettere A-Z, prime 6; se non resta nulla, `CAT`;
2. se è già preso, prime 5 lettere + `A`…`Z`; poi prime 4 + `AA`…`ZZ`.

`UltimoNumero` parte da 0, quindi il prefisso proposto si può correggere finché non nasce il primo articolo.

### D8. Importazione delle categorie

Colonne Categoria e Prefisso, entrambe obbligatorie. La superiore mancante non si può più creare da sola, perché non avrebbe
prefisso: deve esistere già o avere una sua riga valida nel file, in qualunque posizione.

- `ITracciato<T>` acquisisce `void Contesto(IReadOnlyList<T> elementi) { }`, chiamato da `Stati` prima di validare, in
  anteprima e in conferma. Serve a cercare la superiore nel file; in conferma copre anche la superiore deselezionata.
- Prefisso ripetuto nel file: `"p:" + prefisso` tra le `Chiavi`, che dà "Ripetuto alla riga N".
- Prefisso di un'altra categoria esistente: errore in `Valida`. Non va in `ChiaviEsistentiAsync`, perché la riga risulterebbe
  "Già presente".
- Percorso già presente: "Già presente" anche se il prefisso indicato è diverso; la categoria non cambia.
- `CreaAsync` crea prima le superiori, poi le altre.

### D9. Importazione degli articoli

- Sparisce Codice; Categoria diventa obbligatoria. Una categoria inesistente è un errore: prima si importano le categorie.
  `AssicuraAsync` si toglie. Alternativa scartata: inventare il prefisso, che poi resterebbe nei codici.
- Nessun articolo è segnato "Già presente" e le descrizioni ripetute sono ammesse (deciso con l'utente: i dati si puliscono
  prima dell'importazione). `Chiavi` e `ChiaviEsistentiAsync` restituiscono insiemi vuoti. Le istruzioni del modello avvertono
  che ricaricare lo stesso file crea di nuovo gli articoli.
- Un file del vecchio modello non dà errore: la colonna Codice è ignorata come ogni colonna non prevista. Le istruzioni
  del modello dicono che il codice è assegnato alla conferma.
- L'importazione delle giacenze continua a riconoscere gli articoli dal codice.

### D10. Frontend

- Scheda articolo: in creazione niente campo Codice, ma la nota "Il codice viene assegnato al salvataggio"; in modifica
  il codice è in sola lettura. Categoria senza "Nessuna", salvo per un articolo esistente che non ne ha.
- Categorie: campo Prefisso obbligatorio, maiuscolo mentre si scrive, massimo 6; in sola lettura con la spiegazione se
  `prefissoModificabile` è falso. Il prefisso si vede nell'elenco e "Riattiva" lo reinvia.
- `ArticoloInput` perde `codice`: va tolto anche in `aggiornaCampo` e `mostra`, che oggi copiano tutti i campi.

### D11. Articoli simili

`GET /articoli/simili` cerca in `LIKE` parola per parola, non sulla frase intera: "Boiler Quik 20L" deve trovare
"Boiler Quick 20L", e una frase intera no.

1. La descrizione si divide in parole sui caratteri che non sono lettere o cifre; si tengono quelle di almeno 3 caratteri,
   senza ripetizioni, al massimo le prime 8. Se non ne resta nessuna, elenco vuoto.
2. Una parola trova un articolo se la descrizione la contiene: `ILIKE '%parola%'` su `immutable_unaccent("Descrizione")`,
   quindi senza distinzione di maiuscole e accenti.
3. L'articolo è simile se contiene almeno metà delle parole, arrotondata per eccesso.
4. Ordine: parole trovate decrescenti, `similarity` di pg_trgm decrescente, codice. Primi 10, compresi i disattivati, che
   spesso basta riattivare.

| Si scrive | Trova | Parole |
|---|---|---|
| Boiler Quik 20L | Boiler Quick 20L | 2 su 3 |
| Mano d'opera impianto acqua | Manodopera impianto acqua | 4 su 4 |
| Lynx Distributor (M10) LYN060102010 | Lynx Distributor | 2 su 4 |

L'indice `IX_Articoli_Descrizione_trgm` esiste già: nessun indice nuovo. Alternativa scartata: la sola similarità trigram usata
per i soggetti, che su descrizioni lunghe penalizza chi condivide poche parole ma decisive.

Nella scheda, solo in creazione, il riquadro sta sotto la Descrizione e si aggiorna 300 ms dopo l'ultima battuta; una risposta
arrivata in ritardo per un testo già cambiato si scarta. Ogni voce mostra codice, descrizione, categoria, prezzo base e
"Disattivato", e si apre in una nuova scheda del browser per non perdere i dati inseriti. Salvare resta sempre possibile, senza
conferme. Se la ricerca fallisce, la creazione prosegue senza riquadro. Componente dedicato in `shared`, sul modello di
`SoggettiSimiliComponent`.

## Risks / Trade-offs

- [Prefisso poco felice scoperto tardi] → resta modificabile fino al primo codice, e l'elenco lo mostra.
- [Codici di 16 caratteri in tabelle strette e PDF] → controllo a video e sui PDF che stampano il codice.
- [Categoria obbligatoria: gli articoli di Odoo ne sono quasi tutti privi] → il convertitore accetta una categoria
  predefinita in `mappa.json`; meglio sistemarle in Odoo prima.
- [Lo stesso file di articoli confermato due volte li duplica tutti] → avviso nelle istruzioni del modello; accettato, perché
  l'importazione è iniziale e parte da dati puliti.
- [Parole comuni come "kit" danno molti simili] → soglia di metà delle parole, ordine per pertinenza e massimo 10 voci.
- [Molti test creano articoli con un codice scelto] → un helper di test unico che crea categoria e articolo.

## Migration Plan

1. Chiudere e unire `price-lists`; creare il branch `codice-articolo-automatico`.
2. Rilasciare insieme API e frontend: un client vecchio non può più creare categorie (manca il prefisso).
3. Rivedere i prefissi assegnati alle categorie esistenti, poi importare categorie e articoli.

Ritorno indietro: la migration inversa toglie le due colonne; i codici già assegnati restano validi.
