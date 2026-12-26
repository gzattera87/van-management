## Context

Motivazione in proposal.md. Vincoli trovati nel codice:

- Accesso, inviti, ore, assenze, pianificazione e agenda puntano tutti a `Dipendente` (`DipendenteId`).
- Le fatture ricevute, le scadenze e i costi di commessa puntano a `Soggetto` con `Fornitore = true`.
- Il costo delle ore si legge in un punto solo, `CaricatoreConsuntivo.CaricaAsync`, usato da scheda, cruscotto e chiusura. La fattura a consuntivo
  (`FattureCommessa.ConsuntivoAsync`) ricarica invece le ore per conto suo.
- Oggi registrare per la stessa persona sia le ore sia la fattura come costo esterno conta il lavoro due volte.

## Goals / Non-Goals

**Goals**: una sola persona nell'app con due collegamenti (chi lavora e chi fattura); nessun doppio conteggio; dati dei dipendenti e del consulente invariati.

**Non-Goals**: contratti e lettere d'incarico; portale in cui il collaboratore vede i compensi o carica fatture; generazione di scadenze dal maturato;
abbinamento automatico tra fattura e ore; ritenuta d'acconto; collaboratori con ruolo Ufficio; compenso a corpo per singola fase.

## Decisions

### D1. Il collaboratore è un `Dipendente` con un rapporto diverso, collegato a un `Soggetto`

`Dipendenti` (colonne nuove)
| Colonna | Tipo | Note |
|---|---|---|
| Rapporto | smallint NOT NULL DEFAULT 1 | enum `RapportoPersona`: Dipendente 1, Collaboratore 2 |
| SoggettoId | int NULL | FK (AziendaId, SoggettoId) → Soggetti(AziendaId, Id), RESTRICT |

- CHECK `CK_Dipendenti_Rapporto`: `"Rapporto" IN (1, 2)`
- CHECK `CK_Dipendenti_Collaboratore`: `("Rapporto" = 2) = ("SoggettoId" IS NOT NULL) AND ("Rapporto" = 1 OR "Ruolo" = 2)`
- Indice (AziendaId, SoggettoId), **non** unico: un fornitore può mandare più persone.

Alternative scartate:
- *Solo fornitore, con ore proprie*: duplicherebbe accesso, inviti, ore, agenda e pianificazione.
- *Nuova entità `Collaboratore`*: ogni `DipendenteId` diventerebbe un riferimento doppio.
- *Nuovo ruolo*: il ruolo dice cosa si può fare, il rapporto come si è pagati. In officina i permessi sono quelli dell'Operatore.

Il ruolo resta Operatore perché Ufficio e Amministratore vedono margini e, il secondo, gli stipendi. Il nome `Dipendente` nel codice resta: rinominarlo
toccherebbe tutta l'app senza cambiare nulla per chi la usa.

### D2. Cambio di rapporto
Prospetto e stipendi leggono il rapporto attuale, quindi un cambio modificherebbe anche il passato. Si permette solo come correzione. 409 se la persona ha:
- `CompensiMensili`;
- ore o assenze in un mese `Chiuso`;
- verso Collaboratore: assenze di tipo diverso da Altro;
- verso Dipendente: righe di `CostiCommessa` con il suo `CollaboratoreId`.

Se un collaboratore viene assunto davvero si crea una seconda persona. L'email è unica per azienda, quindi prima si cambia quella della vecchia scheda (il collegamento
all'account si azzera, come già oggi) e la si disattiva. Alternativa scartata: storico dei rapporti con decorrenza, troppo per un caso raro.

### D3. Tariffa a ore
Si riusa `CostiDipendenti` senza modifiche: decorrenze, congelamento alla chiusura del mese, riservatezza. Nella scheda l'etichetta diventa "Tariffa oraria concordata",
IVA esclusa. `GET /admin/dipendenti/{id}/costo-effettivo` risponde 409 per un collaboratore.

### D4. Compenso a corpo

`CostiCommessa` (colonna nuova)
| Colonna | Tipo | Note |
|---|---|---|
| CollaboratoreId | int NULL | FK (AziendaId, CollaboratoreId) → Dipendenti(AziendaId, Id), RESTRICT |

- CHECK `CK_CostiCommessa_Collaboratore`: `"CollaboratoreId" IS NULL OR ("Tipo" = 1 AND "FornitoreId" IS NOT NULL)`
- Indice (AziendaId, CollaboratoreId) dove non nullo.
- Con `collaboratoreId` il server imposta `FornitoreId` dal collegamento della persona e ignora quello inviato. Un collaboratore disattivato resta sui costi che lo hanno già.

Una riga è **a corpo** se esiste un `CostoCommessa` con stessa commessa e `CollaboratoreId = DipendenteId`:

```
costo(ora) = 0                                          se a corpo
           = CostoOrarioApplicato                       se il mese è chiuso (vista reale)
           = tariffa in vigore alla data                altrimenti (vista reale)
           = CostoOrarioStandard della lavorazione      vista Ufficio
costo commessa = Σ arrotonda(minuti × costo(ora) / 60) + materiali + Σ CostiCommessa
```

Esempio: 600 min a 28,00 €/h = 280,00 €. Con un corpo di 600,00 €: manodopera 0,00 €, altri costi 600,00 €, minuti effettivi 600.

La regola si applica in lettura, senza segnare le ore: vale qualunque sia l'ordine in cui si inseriscono ore e accordo, e chi registra non deve sapere come è pagato.
Il blocco dopo la chiusura del consuntivo c'è già. Alternativa scartata: un flag "a corpo" sulla registrazione, da tenere allineato e visibile all'Operatore.

La regola sta in un solo metodo del caricatore, usato in tre punti:
1. il costo delle ore in `CaricaAsync`;
2. `Cose(...)`, quindi ricavo stimato **e** fattura a consuntivo: le ore a corpo non diventano righe, il cliente paga il costo esterno con il ricarico;
3. `VerificaMeseService`: niente `CostoMancante` per quelle ore. Il congelamento scrive comunque la tariffa in vigore, se c'è, così eliminare il corpo dà un costo corretto.

Il consuntivo espone `minutiACorpo`, per spiegare perché ci sono ore senza costo.

### D5. Fuori dalle paghe
- `StipendiEndpoints.TabellaAsync` filtra per rapporto; il salvataggio per un collaboratore dà 400.
- `ProspettoOreBuilder` divide le righe: `dipendenti` (con i totali, come oggi) e `collaboratori`. L'Excel usa solo i primi. La pagina li mostra entrambi, perché da lì
  l'Amministratore controlla e corregge le ore.
- Assenze: per un collaboratore solo `Altro`, con etichetta "Indisponibile". Ferie e malattia sono istituti del lavoro dipendente e non vanno raccolti.
- `GiornoSenzaOre` e promemoria giornaliero: per un collaboratore serve un `LavoroPianificato` in quel giorno, su una commessa non annullata.
- L'importazione da Excel continua a creare solo dipendenti.

### D6. Riepilogo
Per fornitore collegato ad almeno un collaboratore, sui mesi scelti:

```
aOre       = Σ arrotonda(minuti × costo(ora) / 60)  sulle ore non a corpo delle sue persone, attività interne comprese
aCorpo     = Σ CostiCommessa.Importo con quel FornitoreId e Data nel periodo (a corpo e altri costi esterni)
maturato   = aOre + aCorpo
fatturato  = Σ Imponibile delle fatture ricevute con Data nel periodo; TD04 in negativo
differenza = maturato − fatturato       (> 0: ancora da fatturare)
```

Esempio: 280,00 + 600,00 − 500,00 = **380,00 €**. Si contano tutti i costi esterni del fornitore, non solo quelli a corpo, perché le sue fatture li comprendono tutti.
Periodo predefinito: da gennaio al mese corrente, perché le fatture arrivano spesso il mese dopo. È un controllo, non un documento: non crea scadenze.

### D7. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`.

| Metodo | Path | Cambia |
|---|---|---|
| GET | /admin/dipendenti?rapporto= | filtro facoltativo; ogni riga con `rapporto`, `soggettoId`, `soggetto` |
| POST, PUT | /admin/dipendenti[/{id}] | request con `rapporto?`, `soggettoId?` |
| GET | /gestione/dipendenti/nomi | in più `rapporto` |
| GET, POST, PUT | /gestione/commesse/{id}/costi[/{costoId}] | in più `collaboratoreId?`; in risposta anche `collaboratore` |
| GET | /gestione e /admin/commesse/{id}/consuntivo | in più `minutiACorpo` |
| GET | prospetto ore (rotta esistente) | in più `collaboratori` |
| GET | occupazione della pianificazione (rotta esistente) | in più `collaboratore` per persona |
| GET | /me | in più `collaboratore` per azienda, per l'etichetta "Indisponibile" |
| GET | /admin/collaboratori/riepilogo?dal=2027-01&al=2027-03 | nuovo |

Risposta del riepilogo:
```json
{ "dal": "2027-01", "al": "2027-03", "righe": [ {
  "soggettoId": 41, "fornitore": "Neri Impianti",
  "persone": [ { "dipendenteId": 9, "nome": "Paolo Neri", "minutiAOre": 600, "minutiACorpo": 0, "minutiSenzaTariffa": 0 } ],
  "aOre": 280.00, "aCorpo": 600.00, "maturato": 880.00, "fatturato": 500.00, "differenza": 380.00, "parziale": false } ] }
```

In PUT un `rapporto` assente lascia quello attuale: una PWA non ancora aggiornata non deve trasformare un collaboratore in dipendente. In POST vale Dipendente.

### D8. Fornitore collegato
`VerificaUtilizzo` considera in uso un soggetto presente in `Dipendenti.SoggettoId`: l'eliminazione lo disattiva. Togliere `Fornitore` a un soggetto collegato dà 409.

## Risks / Trade-offs

- **[Ritenuta d'acconto non gestita]** Una fattura inserita a mano richiede scadenze pari al totale; da XML, se manca il dettaglio dei pagamenti, si crea una scadenza per il totale.
  Con la ritenuta il bonifico è più basso e una parte va versata con F24. → Vale già per i fornitori professionisti: change dedicata, dopo una verifica con il commercialista.
- **[Contributi in fattura]** Rivalsa o cassa previdenziale aumentano l'imponibile rispetto a ore × tariffa. → Il riepilogo è un controllo; la pagina lo ricorda.
- **[Scostamento tra categorie]** Con un corpo il previsto è in manodopera e l'effettivo in altri costi. → Totale e margine sono corretti; la scheda mostra i minuti a corpo.
- **[Accordo misto sulla stessa commessa]** Il corpo copre tutte le ore della persona su quella commessa. → Gli extra si aggiungono come altro costo.
- **[Inquadramento]** Orari e assenze gestiti come per un dipendente possono contare nella valutazione del rapporto di lavoro. → L'app separa paghe, assenze e promemoria;
  il tema resta da vedere con il consulente.

## Migration Plan

1. Migration `Collaboratori`: colonne con default, CHECK, FK e indici. Le persone esistenti diventano Dipendente e i calcoli non cambiano finché nessuno è collaboratore.
2. Prima l'API, poi il frontend: i campi nuovi sono facoltativi.
3. Rollback: la migration inversa toglie le colonne. I collaboratori già inseriti tornerebbero dipendenti, quindi comparirebbero in stipendi e prospetto.
