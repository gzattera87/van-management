# verifica-mese Specification

## Purpose
Verifica del mese prima della chiusura: anomalie, ricalcolo degli importi e chiusura con salvataggio dei totali per cliente.

## Requirements

### Requirement: Anomalie del mese
Il sistema SHALL calcolare per un mese l'elenco delle anomalie, ciascuna con tipo,
descrizione e riferimento all'intervento, al dipendente o al cliente interessato.
Tipi: GiornoSenzaOre (giorno da lunedì a venerdì senza interventi per un
dipendente attivo con RegistraOre), DistanzaMancante, TrasfertaDoppia (più
interventi con lo stesso mezzo, stessa data e stesso indirizzo),
GiornataLunga (oltre 10 ore), ClienteDaVerificare, PrezziNonAggiornati
(prezzo applicato diverso dal listino attuale).

#### Scenario: Trasferta doppia
- **WHEN** il 03/11 Luca e Marco hanno entrambi indicato "Furgone Ducato" per la villa di Giulia Verdi
- **THEN** le anomalie contengono TrasfertaDoppia con i due interventi
- **AND** dal link l'Amministratore apre uno dei due e toglie il mezzo

#### Scenario: Giorno senza ore
- **WHEN** Marco non ha interventi mercoledì 12/11
- **THEN** le anomalie contengono GiornoSenzaOre per Marco il 12/11

#### Scenario: Mese senza anomalie
- **WHEN** nessuna regola trova problemi
- **THEN** la scheda Mese mostra "Nessuna anomalia"

#### Scenario: Anomalia ignorata
- **WHEN** l'Amministratore sceglie "Ignora" su un'anomalia GiornoSenzaOre
- **THEN** l'anomalia non viene più mostrata per quel mese

### Requirement: Ricalcolo del mese
L'Amministratore MUST poter ricalcolare tutti gli interventi di un mese non chiuso
con i prezzi, le distanze e le impostazioni attuali; il sistema SHALL mostrare
prima un'anteprima con il totale attuale, il nuovo totale e gli interventi che cambiano.

#### Scenario: Anteprima
- **WHEN** l'Amministratore chiede il ricalcolo di novembre dopo aver aumentato la tariffa di Luca
- **THEN** il sistema restituisce totale attuale, nuovo totale e l'elenco degli interventi con importo prima/dopo, senza salvare

#### Scenario: Applicazione
- **WHEN** l'Amministratore conferma il ricalcolo
- **THEN** il sistema aggiorna in un'unica transazione prezzi applicati e importi di tutti gli interventi del mese

#### Scenario: Mese chiuso
- **WHEN** l'Amministratore chiede il ricalcolo di un mese Chiuso
- **THEN** il sistema risponde 409

#### Scenario: Prezzi aggiornati dopo il ricalcolo
- **WHEN** il ricalcolo è stato applicato
- **THEN** le anomalie del mese non contengono più PrezziNonAggiornati

### Requirement: Chiusura del mese
La chiusura SHALL salvare per ogni cliente con interventi nel mese i totali
(minuti, manodopera, attrezzature, trasferte, imponibile, aliquota IVA, IVA, totale).
La chiusura MUST essere rifiutata se esistono clienti DaVerificare con interventi
nel mese; le altre anomalie SHALL richiedere solo una conferma esplicita.

#### Scenario: Chiusura con anomalie non bloccanti
- **WHEN** l'Amministratore chiude novembre con 2 giorni senza ore e conferma
- **THEN** novembre passa a Chiuso e vengono salvati i totali per cliente

#### Scenario: Chiusura senza conferma delle anomalie
- **WHEN** l'Amministratore chiude con anomalie aperte senza `confermaAnomalie: true`
- **THEN** il sistema risponde 409 con l'elenco delle anomalie

#### Scenario: Cliente da verificare
- **WHEN** un cliente con interventi nel mese è DaVerificare
- **THEN** il sistema rifiuta la chiusura con "Completa i dati del cliente Bar Centrale"

### Requirement: Giorni coperti da assenza
L'anomalia GiornoSenzaOre MUST NOT essere generata per un giorno in cui il
dipendente ha un'assenza a giornata intera; SHALL essere generata se ha solo
un'assenza a ore e nessun intervento.

#### Scenario: Ferie
- **WHEN** Marco ha Ferie a giornata intera il 12/11 e nessun intervento
- **THEN** le anomalie di novembre non contengono GiornoSenzaOre per Marco il 12/11

#### Scenario: Solo permesso
- **WHEN** Marco ha solo un permesso di 2 h il 13/11 e nessun intervento
- **THEN** le anomalie contengono GiornoSenzaOre per Marco il 13/11
