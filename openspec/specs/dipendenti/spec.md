# dipendenti Specification

## Purpose
Anagrafica dei dipendenti dell'azienda, con ruolo, ore di lavoro al giorno e costo orario aziendale per decorrenza.

## Requirements

### Requirement: Gestione dei dipendenti
L'Amministratore MUST poter elencare, creare, modificare e disattivare i dipendenti con nome,
cognome, email, ruolo, RegistraOre e ore di lavoro al giorno (predefinite 8, maggiori di 0 e al
massimo 24).

#### Scenario: Nuovo dipendente
- **WHEN** l'Amministratore crea "Luca Bianchi", `luca.bianchi@gmail.com`, Operatore
- **THEN** il dipendente è attivo, con 8 ore al giorno, non ancora collegato a un utente
- **AND** Luca può accedere con quell'email

#### Scenario: Email già usata nell'azienda
- **WHEN** l'Amministratore crea un dipendente con un'email già presente, anche con maiuscole diverse
- **THEN** il sistema risponde 409

#### Scenario: Ultimo amministratore
- **WHEN** si disattiva o si cambia ruolo all'unico Amministratore attivo
- **THEN** il sistema risponde 409 con "Deve restare almeno un amministratore attivo"

#### Scenario: Disattivazione
- **WHEN** l'Amministratore disattiva un dipendente
- **THEN** il dipendente non accede più ai dati dell'azienda e il suo storico resta

#### Scenario: Cambio email di un dipendente collegato
- **WHEN** l'Amministratore cambia l'email di un dipendente collegato a un utente
- **THEN** il collegamento si azzera e avviene di nuovo con la nuova email

#### Scenario: Ore al giorno fuori intervallo
- **WHEN** si salva un dipendente con 0 o 25 ore al giorno
- **THEN** il sistema risponde 400 sul campo `oreGiornata`

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore di A apre un dipendente dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Ufficio
- **WHEN** un utente Ufficio chiama `GET /api/v1/aziende/{aziendaId}/admin/dipendenti`
- **THEN** il sistema risponde 403

### Requirement: Costo orario con decorrenza
L'Amministratore MUST poter registrare il costo orario aziendale di un dipendente con la data da
cui vale. Per una data SHALL valere il costo con la decorrenza più recente non successiva.

#### Scenario: Aumento da una data
- **GIVEN** Luca costa 24,00 €/h dal 01/01/2027
- **WHEN** l'Amministratore registra 25,50 €/h dal 01/07/2027
- **THEN** il costo al 30/06/2027 è 24,00 e al 01/07/2027 è 25,50

#### Scenario: Data precedente alla prima decorrenza
- **WHEN** si chiede il costo di Luca al 31/12/2026
- **THEN** il costo risulta assente, non zero

#### Scenario: Due costi con la stessa decorrenza
- **WHEN** l'Amministratore registra un secondo costo con la stessa data
- **THEN** il sistema risponde 409

#### Scenario: Costo non positivo
- **WHEN** l'Amministratore registra un costo di 0 o negativo
- **THEN** il sistema risponde 400
