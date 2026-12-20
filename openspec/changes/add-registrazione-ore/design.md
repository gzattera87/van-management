## Goals / Non-Goals

**Goals**: registrare una giornata in meno di un minuto da smartphone; un solo posto per il costo della manodopera.

**Non-Goals**: timbratura in entrata e uscita, cronometro, posizione GPS, proposte ai colleghi di squadra, calcolo di
straordinari e maggiorazioni.

## Decisions

### D1. Una riga, un'attività
In green-sheets un intervento conteneva più righe, attrezzature e trasferta. Qui ogni registrazione è una riga sola.

`RegistrazioneOre` (`IDiAzienda`, `IConAudit`, `IConAutore`)
| Colonna | Tipo | Note |
|---|---|---|
| Id, AziendaId, DipendenteId | int | FK composita |
| Data | date | |
| CommessaId, FaseId | int | NULL per le attività interne; la fase appartiene alla commessa |
| TipoLavorazioneId | int | dalla fase, oppure scelto |
| Minuti | int | > 0, multiplo di `ArrotondamentoMinuti` |
| Note | varchar(500) | obbligatorie per le attività interne |
| ChiaveClient | uuid | NULL; UNIQUE (AziendaId, ChiaveClient) |
| CostoOrarioApplicato | numeric(12,4) | NULL finché il mese non è Chiuso |

CHECK: FaseId valorizzata ⇒ CommessaId valorizzata. Indici (AziendaId, Data), (CommessaId), (DipendenteId, Data).

`Assenza`: come nel tag, con Tipo Ferie 1, Permesso 2, Malattia 3, Infortunio 4, Altro 5 (Maltempo non serve).
`PeriodoMensile`, `RegistroPeriodo`: come nel tag, senza i totali per cliente.

### D2. Regole sulle ore
- Data non futura, nel fuso dell'azienda. Oltre 16 ore al giorno → 400; oltre 10 ore → avviso.
- Commessa in stato InLavorazione, Sospesa o Completata. Su DaIniziare con veicolo la prima registrazione la porta
  InLavorazione. Consegnata → solo Amministratore; Annullata → 409.
- Registrare ore su una fase DaFare la porta InCorso.
- L'Operatore vede e modifica solo le proprie; `dipendenteId` inviato da lui è ignorato.
- Stessa `ChiaveClient` dello stesso dipendente → 200 con la registrazione esistente.

### D3. Costo della manodopera
Il costo in vigore si legge da `CostoInVigore.Alla(...)`. Alla chiusura del mese si scrive in `CostoOrarioApplicato` di ogni
riga; alla riapertura si svuota. Così una decorrenza inserita in ritardo corregge i mesi aperti ma non quelli chiusi.
Un costo assente è l'anomalia `CostoMancante`, che blocca la chiusura.

### D4. Anomalie del mese
GiornoSenzaOre (giorni lavorativi non festivi, dipendente con RegistraOre e senza assenza intera), GiornataLunga, OreSuAssenza,
CostoMancante (bloccante), AttivitaInterneElevate (oltre il 20% delle ore del dipendente nel mese). Le non bloccanti si ignorano
una per una o si confermano alla chiusura.

### D5. Riservatezza delle assenze
Malattia e infortunio sono dati sulla salute. Il tipo lo vedono solo l'interessato e l'Amministratore; all'Ufficio arriva
"Assente". Non si chiedono diagnosi né certificati: il campo note lo ricorda.

### D6. Senza rete
IndexedDB per azienda e utente: commesse attive con fasi, proprie ore delle ultime 4 settimane, coda. Ogni elemento della coda
ha tipo, carico e `ChiaveClient`, così `add-magazzino` potrà aggiungere i prelievi. Invio in ordine, attesa crescente su errori
di rete o 5xx; i 4xx restano "Da correggere" senza fermare gli altri. Le foto non vanno in coda: richiedono la rete.

### D7. Endpoint
Sotto `/api/v1/aziende/{aziendaId}`.

| Metodo | Path |
|---|---|
| GET, POST | /ore?dal=&al= · PUT, DELETE /ore/{id} (proprie) |
| GET, POST, DELETE | /assenze (proprie) |
| GET, POST, PUT, DELETE | /admin/ore (tutte, con filtri) · /admin/assenze |
| GET | /gestione/commesse/{id}/ore (nomi, fasi, minuti; nessun costo) |
| GET | /admin/periodi/{anno}/{mese} (stato e anomalie) |
| POST | /admin/periodi/{anno}/{mese}/avvia-verifica · /riapri · /chiudi |
| GET | /admin/prospetto-ore?anno=&mese= · /admin/prospetto-ore/excel |

### D8. Area Officina
Schede: **Oggi** (ore del giorno, totale, pulsante "Registra"), **Lavori**, **Storico**. La registrazione propone le ultime
commesse usate, poi la fase, poi durate a pulsanti (30 min, 1, 2, 4, 8 ore) e incrementi.

## Risks / Trade-offs

- Registrare a fine giornata è meno preciso di un cronometro, ma richiede un solo gesto.
- Su iPhone lo spazio locale di una PWA non installata può essere svuotato: l'app invita a installarla e avvisa se la coda non è vuota.
