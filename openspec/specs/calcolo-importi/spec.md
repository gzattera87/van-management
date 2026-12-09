# calcolo-importi Specification

## Purpose
Regole di valorizzazione degli interventi: manodopera, attrezzature e trasferte, calcolate solo dal server con prezzi storicizzati sulle righe.

## Requirements

### Requirement: Valorizzazione della manodopera
Per ogni riga di attività il sistema SHALL applicare la tariffa oraria del tipo di
attività se valorizzata, altrimenti il CostoOrario del dipendente dell'intervento,
e SHALL calcolare `Importo = arrotonda(Minuti / 60 × Tariffa, 2)`.

#### Scenario: Tariffa del dipendente
- **WHEN** Luca (32,00 €/h) registra Tosatura prato (senza tariffa propria) per 2 h 30
- **THEN** la riga ha TariffaApplicata 32,00 e Importo 80,00

#### Scenario: Tariffa dell'attività
- **WHEN** Luca registra Progettazione (60,00 €/h) per 1 h 15
- **THEN** la riga ha TariffaApplicata 60,00 e Importo 75,00

### Requirement: Valorizzazione di attrezzature e materiali
Per ogni utilizzo il sistema SHALL calcolare `Importo = arrotonda(Quantita × Costo, 2)`,
dove la quantità è in ore per le attrezzature a costo orario e in unità per quelle
a costo unitario, salvando tipo di costo e costo applicati.

#### Scenario: Attrezzatura oraria
- **WHEN** l'intervento usa Decespugliatore (5,00 €/h) per 1,5 h
- **THEN** l'utilizzo ha Importo 7,50

#### Scenario: Materiale unitario
- **WHEN** l'intervento usa Terriccio (8,00 €/sacco) quantità 6
- **THEN** l'utilizzo ha Importo 48,00

#### Scenario: Quantità non valida
- **WHEN** un utilizzo ha quantità 0 o negativa
- **THEN** il sistema risponde 400

### Requirement: Valorizzazione della trasferta
Se l'intervento indica un mezzo, il sistema SHALL calcolare i km come KmManuali se
presenti, altrimenti DistanzaKm dell'indirizzo × 2 se ContaAndataRitorno (× 1 altrimenti);
il costo al km SHALL essere quello del mezzo o, se vuoto, quello predefinito;
`ImportoTrasferta = arrotonda(Km × CostoKm, 2)`, oppure 0 se il cliente ha
AddebitaTrasferta = false. Senza mezzo la trasferta è 0 km e 0,00 €.

#### Scenario: Trasferta standard
- **WHEN** l'indirizzo dista 12,4 km, si conta andata e ritorno e il furgone costa 0,45 €/km
- **THEN** l'intervento ha KmTrasferta 24,8 e ImportoTrasferta 11,16

#### Scenario: Passeggero
- **WHEN** un dipendente registra l'intervento senza mezzo perché viaggiava con un collega
- **THEN** l'intervento ha KmTrasferta 0 e ImportoTrasferta 0,00

#### Scenario: Cliente senza addebito trasferta
- **WHEN** il cliente ha AddebitaTrasferta = false
- **THEN** i km vengono registrati ma ImportoTrasferta è 0,00

#### Scenario: Km manuali
- **WHEN** il dipendente indica 40 km manuali
- **THEN** KmTrasferta è 40,0 indipendentemente dalla distanza dell'indirizzo

#### Scenario: Distanza mancante
- **WHEN** l'intervento ha un mezzo, nessun km manuale e l'indirizzo non ha distanza
- **THEN** l'intervento viene salvato con KmTrasferta nullo, ImportoTrasferta 0,00 e il flag `DistanzaMancante`
- **AND** l'Amministratore lo vede segnalato nella vista amministrativa

### Requirement: Totale e storicizzazione
Il sistema SHALL salvare sull'intervento i totali ImportoManodopera,
ImportoAttrezzature, ImportoTrasferta e ImportoTotale, e SHALL salvare su ogni riga
il prezzo applicato. Gli importi MUST essere calcolati solo dal server.

#### Scenario: Listini separati per azienda
- **WHEN** l'azienda B ha un'attività con lo stesso nome ma tariffa diversa
- **THEN** gli interventi dell'azienda A usano solo i prezzi e le impostazioni dell'azienda A

#### Scenario: Importi inviati dal client
- **WHEN** il client invia campi di importo o tariffa nella richiesta
- **THEN** il sistema li ignora e calcola i valori da sé

#### Scenario: Prezzo cambiato dopo il salvataggio
- **WHEN** dopo il salvataggio di un intervento l'Amministratore cambia il costo di un'attrezzatura usata
- **THEN** l'intervento mantiene il costo applicato al momento del salvataggio finché non viene modificato o ricalcolato
