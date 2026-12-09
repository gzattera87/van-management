## 1. Backend

- [ ] 1.1 Endpoint `suggerimenti` (recenti, frequenti, ultimo mezzo)
- [ ] 1.2 Endpoint `ultima-visita`
- [ ] 1.3 Endpoint `copia-giornata` transazionale con validazione e ricalcolo; stato del mese di destinazione con `IStatoPeriodo`
- [ ] 1.4 Entità `PropostaIntervento` e migration `ProposteSquadra`
- [ ] 1.5 `colleghiIds` in creazione/modifica intervento: creazione, aggiunta e rimozione proposte
- [ ] 1.6 Endpoint proposte: elenco, conferma (con righe modificate), ignora
- [ ] 1.7 `colleghi` in `/cataloghi`
- [ ] 1.8 Proposte e stato del mese con `IStatoPeriodo`: non confermabili in un mese non modificabile
- [ ] 1.9 Anomalia `PropostaInAttesa` in `VerificaMeseService` (chiave stabile, "ignora")

## 2. Frontend

- [ ] 2.1 `PosizioneService` con Capacitor Geolocation e Haversine sui clienti in cache
- [ ] 2.2 Selettore cliente con banner "vicino a te" e recenti
- [ ] 2.3 Pulsante "Come l'ultima volta" con omissione delle voci disattivate
- [ ] 2.4 Chip durate, attività e attrezzature frequenti; mezzo preselezionato
- [ ] 2.5 Chip colleghi "Con me c'erano…"
- [ ] 2.6 Card proposte nella scheda Oggi: Conferma, Modifica, Ignora
- [ ] 2.7 "Copia un altro giorno…" con selettore data
- [ ] 2.8 Bozza automatica con richiesta di ripresa

## 3. Test

- [ ] 3.1 Suggerimenti: recenti distinti e ordinati; frequenti sugli ultimi 60 giorni
- [ ] 3.2 Copia giornata: copia solo i propri; rollback se un'anagrafica è disattivata
- [ ] 3.3 Proposte: creazione, conferma senza mezzo e attrezzature, ignora, destinatario errato → 404
- [ ] 3.4 Eliminazione dell'intervento d'origine annulla le proposte in attesa
- [ ] 3.5 Collega con RegistraOre = false → 400
- [ ] 3.8 Isolamento: proposte e colleghi limitati all'azienda corrente
- [ ] 3.6 Unit test Haversine e scelta del più vicino entro 300 m
- [ ] 3.7 e2e: intervento ripetitivo con geolocalizzazione simulata in meno di 5 interazioni
