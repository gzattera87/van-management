# dipendenti Specification

## Purpose
Gestione dei dipendenti dell'azienda con ruolo, tariffe e abilitazione alla registrazione delle ore.

## Requirements

### Requirement: Gestione dei dipendenti
L'Amministratore MUST poter elencare, creare, modificare e disattivare i dipendenti
con nome, cognome, email, ruolo, RegistraOre, CostoOrario, CostoInternoOrario e
ore di lavoro al giorno (default 8, maggiori di 0 e al massimo 24), usate come
capienza giornaliera nella pianificazione.

#### Scenario: Nuovo operatore
- **WHEN** l'Amministratore crea "Luca Bianchi", `luca.bianchi@gmail.com`, Operatore, CostoOrario 32,00
- **THEN** il dipendente viene salvato attivo nell'azienda corrente, non ancora collegato ad alcun utente
- **AND** Luca può accedere con quell'email al primo login

#### Scenario: Costo orario obbligatorio per chi registra ore
- **WHEN** l'Amministratore salva un dipendente con RegistraOre = true senza CostoOrario
- **THEN** il sistema risponde 400 con errore sul campo `costoOrario`

#### Scenario: Email duplicata nella stessa azienda
- **WHEN** l'Amministratore crea un dipendente con un'email già usata nella sua azienda (anche con maiuscole diverse)
- **THEN** il sistema risponde 409

#### Scenario: Stessa email in un'altra azienda
- **WHEN** l'email è già usata da un dipendente di un'altra azienda
- **THEN** il sistema salva il dipendente e, se l'utente esiste già, lo collega subito

#### Scenario: Disattivazione
- **WHEN** l'Amministratore disattiva un dipendente
- **THEN** il dipendente non può più accedere ai dati dell'azienda (404)
- **AND** i suoi interventi già registrati restano nei report

#### Scenario: Non si toglie l'ultimo Amministratore
- **WHEN** l'Amministratore disattiva o declassa a Operatore l'unico Amministratore attivo della sua azienda
- **THEN** il sistema risponde 409 con "Deve restare almeno un amministratore attivo"

#### Scenario: Cambio email di un dipendente già collegato
- **WHEN** l'Amministratore cambia l'email di un dipendente collegato a un utente
- **THEN** il sistema azzera UtenteId, così il collegamento avviene di nuovo con la nuova email

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A chiama `GET /api/v1/aziende/{idA}/admin/dipendenti/{id}` con l'Id di un dipendente dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Operatore che chiama la gestione dipendenti
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/dipendenti`
- **THEN** il sistema risponde 403

#### Scenario: Ore di lavoro al giorno predefinite
- **WHEN** l'Amministratore crea un dipendente senza indicare le ore di lavoro al giorno
- **THEN** il dipendente viene salvato con 8 ore di lavoro al giorno

#### Scenario: Dipendente part-time
- **WHEN** l'Amministratore imposta 4 ore di lavoro al giorno per Ahmed
- **THEN** il sistema salva 4 e la capienza giornaliera di Ahmed nella pianificazione diventa 4 h

#### Scenario: Ore di lavoro al giorno fuori intervallo
- **WHEN** l'Amministratore salva un dipendente con 0 o 25 ore di lavoro al giorno
- **THEN** il sistema risponde 400 con errore sul campo `oreGiornata`

#### Scenario: Dipendenti esistenti
- **WHEN** viene applicato l'aggiornamento a un'azienda con dipendenti già registrati
- **THEN** ogni dipendente esistente ha 8 ore di lavoro al giorno

#### Scenario: Operatore senza ore altrui
- **WHEN** un Operatore riceve i dati dei colleghi (agenda, proposte)
- **THEN** la risposta non contiene le ore di lavoro al giorno dei colleghi

### Requirement: Cambio della tariffa non retroattivo
Il cambio di CostoOrario SHALL valere per gli interventi salvati o ricalcolati
dopo la modifica e MUST NOT cambiare gli importi dei mesi chiusi.

#### Scenario: Aumento della tariffa a metà mese
- **WHEN** l'Amministratore porta CostoOrario di Luca da 32,00 a 34,00 il 15 del mese
- **THEN** gli interventi già salvati mantengono 32,00 finché non vengono modificati o ricalcolati
- **AND** gli interventi dei mesi chiusi restano invariati
