# distanze Specification

## Purpose
Calcolo della distanza stradale dalla sede ai luoghi di intervento, distanza manuale, sede dell'azienda e contenimento dell'uso del servizio geografico a pagamento.

## Requirements

### Requirement: Calcolo automatico della distanza dalla sede
Al salvataggio di un indirizzo nuovo o con via, CAP o comune modificati, il
sistema SHALL ricavarne le coordinate e la distanza stradale in km (sola andata,
un decimale) dalla sede dell'azienda a cui appartiene il cliente, salvandole sull'indirizzo.

#### Scenario: Indirizzo trovato
- **WHEN** l'Amministratore salva "Via Roma 12, 20900 Monza (MB)"
- **THEN** l'indirizzo ha latitudine, longitudine, DistanzaKm e StatoDistanza = Calcolata

#### Scenario: Indirizzo non trovato
- **WHEN** il servizio geografico non trova l'indirizzo
- **THEN** l'indirizzo viene salvato con StatoDistanza = NonTrovato
- **AND** l'app mostra "Distanza non calcolata: correggi l'indirizzo o inseriscila a mano"

#### Scenario: Servizio non raggiungibile
- **WHEN** il servizio geografico non risponde entro 5 secondi o restituisce un errore di quota
- **THEN** l'indirizzo viene salvato con StatoDistanza = DaCalcolare
- **AND** un nuovo tentativo avviene al successivo ricalcolo o al pulsante "Ricalcola"

#### Scenario: Sede non impostata
- **WHEN** si salva un indirizzo e la sede non ha coordinate
- **THEN** l'indirizzo viene geocodificato e resta con StatoDistanza = DaCalcolare

### Requirement: Distanza manuale
L'Amministratore MUST poter inserire a mano la distanza di un indirizzo; una
distanza manuale MUST NOT essere sovrascritta dai calcoli automatici finché
l'Amministratore non sceglie "Torna al calcolo automatico".

#### Scenario: Correzione manuale
- **WHEN** l'Amministratore imposta 14,5 km sull'indirizzo
- **THEN** StatoDistanza diventa Manuale e DistanzaKm = 14,5

#### Scenario: Ricalcolo che salta le distanze manuali
- **WHEN** viene eseguito il ricalcolo di tutte le distanze
- **THEN** gli indirizzi con StatoDistanza = Manuale restano invariati

### Requirement: Sede dell'azienda
L'Amministratore MUST poter impostare l'indirizzo della sede nelle impostazioni;
il sistema SHALL geocodificarlo e, se cambia, SHALL ricalcolare le distanze di tutti
gli indirizzi attivi non manuali.

#### Scenario: Cambio sede
- **WHEN** l'Amministratore cambia l'indirizzo della sede
- **THEN** il sistema geocodifica la sede e avvia il ricalcolo delle distanze
- **AND** l'app mostra l'avanzamento "Ricalcolate 37 di 52"

#### Scenario: Cambio sede di un'altra azienda
- **WHEN** l'azienda B cambia la propria sede
- **THEN** le distanze degli indirizzi dell'azienda A non vengono ricalcolate

#### Scenario: Le distanze non cambiano i mesi chiusi
- **WHEN** le distanze vengono ricalcolate
- **THEN** i km e gli importi di trasferta degli interventi nei mesi chiusi restano invariati

### Requirement: Uso contenuto del servizio a pagamento
Il sistema MUST chiamare il servizio geografico solo quando l'indirizzo cambia o su
richiesta esplicita, e MUST NOT chiamarlo durante l'inserimento degli interventi
o la generazione dei report.

#### Scenario: Salvataggio senza modifiche all'indirizzo
- **WHEN** l'Amministratore modifica solo le note di accesso di un indirizzo già calcolato
- **THEN** il sistema non chiama il servizio geografico

#### Scenario: Operatore e distanze
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/indirizzi/{id}/ricalcola`
- **THEN** il sistema risponde 403
