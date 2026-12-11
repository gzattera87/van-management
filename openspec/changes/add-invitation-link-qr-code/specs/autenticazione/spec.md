# Spec Delta

## MODIFIED Requirements

### Requirement: Account utente e collegamento ai dipendenti
Al primo accesso il sistema MUST creare un `Utente` con Firebase UID ed email, e
SHALL collegarlo (UtenteId) a ogni Dipendente, in qualunque azienda, con la stessa
email (confronto case-insensitive) e senza utente collegato. Il collegamento SHALL
essere ripetuto a ogni accesso, così un dipendente censito in seguito viene
collegato al login successivo. Un Utente SHALL essere collegato a un Dipendente
anche accettandone l'invito (vedi `inviti-dipendenti`), con qualunque email.

#### Scenario: Primo accesso di un dipendente censito
- **WHEN** `mario.rossi@gmail.com`, verificato, accede per la prima volta
- **AND** esiste un Dipendente attivo con quell'email nell'azienda "Verde Brianza"
- **THEN** il sistema crea l'Utente e collega il Dipendente
- **AND** `/me` elenca "Verde Brianza" tra le aziende dell'utente

#### Scenario: Persona censita in due aziende
- **WHEN** un utente ha la stessa email come Dipendente in due aziende
- **THEN** dopo il login è collegato a entrambe e l'app mostra il selettore dell'azienda

#### Scenario: Account non censito
- **WHEN** un utente autenticato non è collegato ad alcun Dipendente attivo e non è Gestore della piattaforma
- **THEN** `/me` restituisce un elenco di aziende vuoto
- **AND** l'app mostra "Il tuo account non è abilitato: chiedi all'amministratore" con il pulsante "Esci"
- **AND** la pagina spiega "Se hai ricevuto un link o un QR code di invito, aprilo o inquadralo con la fotocamera"

#### Scenario: Dipendente già collegato a un altro utente
- **WHEN** un Dipendente è già collegato a un Utente e un altro Utente con la stessa email accede
- **THEN** il sistema non cambia il collegamento esistente

#### Scenario: Collegamento tramite invito con un'email diversa
- **WHEN** un utente con email `luca.b.92@gmail.com` accetta l'invito del Dipendente censito come `luca.bianchi@gmail.com`
- **THEN** il Dipendente è collegato a quell'utente e `/me` elenca la sua azienda
- **AND** ai login successivi il collegamento resta invariato
