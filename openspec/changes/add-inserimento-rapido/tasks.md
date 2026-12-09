## 1. Backend

- [x] 1.1 Endpoint `suggerimenti` (recenti, frequenti, ultimo mezzo)
- [x] 1.2 Endpoint `ultima-visita`
- [x] 1.3 Endpoint `copia-giornata` transazionale con validazione e ricalcolo; stato del mese di destinazione con `IStatoPeriodo`
- [x] 1.4 Entità `PropostaIntervento` e migration `ProposteSquadra`
- [x] 1.5 `colleghiIds` in creazione/modifica intervento: creazione, aggiunta e rimozione proposte
- [x] 1.6 Endpoint proposte: elenco, conferma (con righe modificate), ignora
- [x] 1.7 `colleghi` in `/cataloghi`
- [x] 1.8 Proposte e stato del mese con `IStatoPeriodo`: non confermabili in un mese non modificabile
- [x] 1.9 Anomalia `PropostaInAttesa` in `VerificaMeseService` (chiave stabile, "ignora")

## 2. Frontend

- [x] 2.1 `PosizioneService` con Capacitor Geolocation e Haversine sui clienti in cache
- [x] 2.2 Selettore cliente con banner "vicino a te" e recenti
- [x] 2.3 Pulsante "Come l'ultima volta" con omissione delle voci disattivate
- [x] 2.4 Chip durate, attività e attrezzature frequenti; mezzo preselezionato
- [x] 2.5 Chip colleghi "Con me c'erano…"
- [x] 2.6 Card proposte nella scheda Oggi: Conferma, Modifica, Ignora
- [x] 2.7 "Copia un altro giorno…" con selettore data
- [x] 2.8 Bozza automatica con richiesta di ripresa

## 3. Test

- [x] 3.1 Suggerimenti: recenti distinti e ordinati; frequenti sugli ultimi 60 giorni
- [x] 3.2 Copia giornata: copia solo i propri; rollback se un'anagrafica è disattivata
- [x] 3.3 Proposte: creazione, conferma senza mezzo e attrezzature, ignora, destinatario errato → 404
- [x] 3.4 Eliminazione dell'intervento d'origine annulla le proposte in attesa
- [x] 3.5 Collega con RegistraOre = false → 400
- [x] 3.8 Isolamento: proposte e colleghi limitati all'azienda corrente
- [x] 3.6 Unit test Haversine e scelta del più vicino entro 300 m
- [x] 3.7 e2e: intervento ripetitivo con geolocalizzazione simulata in meno di 5 interazioni
