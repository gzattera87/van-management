## Context

Obiettivo misurabile: un intervento ripetitivo si registra in **meno di 20 secondi**
(apri → cliente proposto → "Come l'ultima volta" → Salva). Tutto ciò che serve ai
suggerimenti è già sul dispositivo (clienti con coordinate, cataloghi) oppure si
ottiene con un'unica chiamata leggera.

## Decisions

### Cliente più vicino (solo client)
`navigator.geolocation.getCurrentPosition({ enableHighAccuracy: true, timeout: 5000, maximumAge: 60000 })`
tramite `@capacitor/geolocation` (che sul web usa la stessa API).
Distanza con formula di Haversine sugli indirizzi dell'azienda corrente in cache di `ClientiService`;
soglia 300 m; se più indirizzi sono nel raggio vince il più vicino.
Nessun endpoint, nessun dato di posizione salvato: niente implicazioni di
tracciamento dei lavoratori (art. 4 Statuto dei lavoratori) né nuove informative.

### Suggerimenti personali
| Metodo | Path | Response |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/interventi/suggerimenti | `{ indirizziRecenti: [ {clienteId, indirizzoClienteId, data} ×6 ], attivitaFrequenti: [id ×6], attrezzatureFrequenti: [id ×6], ultimoMezzoId }` |
| GET | /api/v1/aziende/{aziendaId}/interventi/ultima-visita?indirizzoClienteId= | intervento del dipendente più recente in quell'indirizzo (DTO operatore) o 204 |
| POST | /api/v1/aziende/{aziendaId}/interventi/copia-giornata | `{ daData, aData }` → 201 `{ creati: n }` |

Frequenze calcolate con `GROUP BY` sugli ultimi 60 giorni del dipendente; la
risposta è cacheata nell'app per la sessione e invalidata al salvataggio.

`copia-giornata` in transazione: carica gli interventi del dipendente in `daData`,
valida ognuno con le regole correnti (anagrafiche attive, stato periodo di `aData`,
limite ore), ricalcola gli importi con i prezzi in vigore; se uno fallisce
rollback totale. Le note e le proposte ai colleghi non vengono copiate.

### Lavoro di squadra

#### PropostaIntervento
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| InterventoOrigineId | int | FK → Intervento ON DELETE CASCADE, NOT NULL |
| DestinatarioId | int | NOT NULL; FK composita (AziendaId, DestinatarioId) → Dipendente |
| Stato | smallint | NOT NULL (InAttesa=1, Confermata=2, Ignorata=3) |
| InterventoCreatoId | int | NULL, FK → Intervento ON DELETE SET NULL |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: UNIQUE (InterventoOrigineId, DestinatarioId); (AziendaId, DestinatarioId, Stato).

La request di creazione/modifica dell'intervento accetta `colleghiIds: []`.
In modifica: si aggiungono proposte per i nuovi colleghi; quelle InAttesa dei
colleghi tolti vengono eliminate; le Confermate restano.
L'eliminazione dell'intervento d'origine cancella a cascata le proposte (quelle già
confermate hanno generato interventi autonomi, che restano).

| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/proposte?data= | proposte InAttesa del dipendente; con mittente, cliente, indirizzo, attività e durate |
| POST | /api/v1/aziende/{aziendaId}/proposte/{id}/conferma | body facoltativo con le righe attività modificate → 201 con l'intervento |
| POST | /api/v1/aziende/{aziendaId}/proposte/{id}/ignora | 204 |

La conferma passa dallo stesso servizio di creazione degli interventi (stesse
validazioni e calcolo), con `MezzoId = null` e nessun utilizzo di attrezzature.

### Bozza
`BozzaInterventoService` salva il form (signal → `effect`) in `Preferences` con chiave
`bozza-intervento:{aziendaId}:{dipendenteId}`; debounce 500 ms; cancellata al salvataggio o "Scarta".

### UI del modulo (ordine definitivo)
1. Banner "Trovato vicino a te" o chip dei recenti + ricerca;
2. pulsante "Come l'ultima volta (gg/mm)" sotto l'indirizzo, se disponibile;
3. chip attività frequenti → aggiungono una riga con durata vuota e il focus sui chip durata;
4. chip attrezzature frequenti;
5. mezzo (segment, preselezionato) e "Con me c'erano…" (chip colleghi);
6. Salva.
Nella scheda Oggi, sopra gli interventi: card delle proposte in attesa e azione
"Copia un altro giorno…" nel menu.

## Risks / Trade-offs

- GPS impreciso in mezzo al verde o in aree con edifici alti: è solo una
  proposta, sempre modificabile.
- Le proposte duplicano le durate di chi registra: è voluto, chi è arrivato dopo
  le corregge prima di confermare.
