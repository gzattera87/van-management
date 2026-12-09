# clienti Specification

## Purpose
Anagrafica dei clienti con indirizzi multipli, visibilità per gli operatori e suggerimento di nuovi clienti dal campo.

## Requirements

### Requirement: Anagrafica clienti
L'Amministratore MUST poter elencare, cercare, creare, modificare e disattivare i
clienti con tipo, nome, dati fiscali facoltativi, contatti, note e AddebitaTrasferta.

#### Scenario: Nuovo cliente privato
- **WHEN** l'Amministratore crea il cliente Privato "Giulia Verdi" con un indirizzo
- **THEN** il cliente viene salvato attivo con AddebitaTrasferta = true
- **AND** l'indirizzo diventa il predefinito

#### Scenario: Partita IVA non valida
- **WHEN** l'Amministratore inserisce una P.IVA che non ha 11 cifre o ha il carattere di controllo errato
- **THEN** il sistema risponde 400 con errore sul campo `partitaIva`

#### Scenario: Ricerca
- **WHEN** l'Amministratore scrive "verdi" nella ricerca
- **THEN** l'elenco mostra i clienti il cui nome, comune di un indirizzo o etichetta contiene "verdi", senza distinzione di maiuscole e accenti

#### Scenario: Cliente di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A apre `admin/clienti/{id}` con l'Id di un cliente dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Elenco limitato all'azienda
- **WHEN** un Operatore dell'azienda A chiama `GET /api/v1/aziende/{idA}/clienti`
- **THEN** riceve solo i clienti dell'azienda A

#### Scenario: Disattivazione di un cliente con interventi
- **WHEN** l'Amministratore elimina un cliente che ha interventi
- **THEN** il sistema lo disattiva e il cliente resta nei report dei mesi in cui ha interventi

### Requirement: Indirizzi multipli per cliente
Ogni cliente MUST avere almeno un indirizzo attivo e MAY averne più di uno;
esattamente uno degli indirizzi attivi SHALL essere il predefinito.

#### Scenario: Secondo indirizzo
- **WHEN** l'Amministratore aggiunge a "Giulia Verdi" l'indirizzo "Casa al mare"
- **THEN** il cliente ha due indirizzi e il predefinito resta il primo

#### Scenario: Cambio del predefinito
- **WHEN** l'Amministratore imposta "Casa al mare" come predefinito
- **THEN** il precedente indirizzo smette di essere predefinito

#### Scenario: Ultimo indirizzo attivo
- **WHEN** l'Amministratore elimina l'unico indirizzo attivo di un cliente attivo
- **THEN** il sistema risponde 409

#### Scenario: Indirizzo aggiunto a un cliente di un'altra azienda
- **WHEN** si chiama `POST .../clienti/{id}/indirizzi` con l'Id di un cliente di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Indirizzo usato negli interventi
- **WHEN** l'Amministratore elimina un indirizzo usato in un intervento
- **THEN** il sistema lo disattiva invece di cancellarlo

### Requirement: Clienti visibili agli operatori
Il sistema SHALL esporre agli Operatori i clienti attivi con nome, indirizzi
attivi, coordinate e note di accesso, senza dati fiscali, contatti economici,
distanze né il flag AddebitaTrasferta.

#### Scenario: Elenco per l'operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/clienti`
- **THEN** riceve per ogni cliente `id`, `nome`, `indirizzi[]` con `id`, `etichetta`, `indirizzoCompleto`, `latitudine`, `longitudine`, `noteAccesso`, `predefinito`
- **AND** la risposta non contiene `partitaIva`, `codiceFiscale`, `distanzaKm`, `addebitaTrasferta`

#### Scenario: Operatore sull'anagrafica amministrativa
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/clienti`
- **THEN** il sistema risponde 403

### Requirement: Suggerimento di un nuovo cliente dall'operatore
Un Operatore MAY creare un cliente o un indirizzo mancante con i soli nome e
indirizzo; il record SHALL nascere con `DaVerificare = true` e l'Amministratore
SHALL vederlo evidenziato finché non lo conferma.

#### Scenario: Cliente nuovo trovato sul posto
- **WHEN** un Operatore crea dal modulo di inserimento il cliente "Bar Centrale" con indirizzo
- **THEN** il cliente viene creato con DaVerificare = true e si può usare subito nell'intervento
- **AND** nell'elenco clienti dell'Amministratore compare con l'etichetta "Da verificare"

#### Scenario: Conferma dell'amministratore
- **WHEN** l'Amministratore completa i dati e sceglie "Conferma"
- **THEN** DaVerificare diventa false

#### Scenario: Unione con un cliente esistente
- **WHEN** l'Amministratore sceglie "Unisci a…" su un cliente da verificare indicando un cliente esistente
- **THEN** gli indirizzi e gli interventi passano al cliente esistente e il cliente suggerito viene eliminato
