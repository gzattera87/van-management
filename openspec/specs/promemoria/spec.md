# promemoria Specification

## Purpose
Ricordare con notifiche push ai dipendenti di registrare il lavoro e di confermare le proposte di squadra, e agli Amministratori di chiudere il mese.

## Requirements

### Requirement: Attivazione delle notifiche sul dispositivo
L'app SHALL proporre l'attivazione delle notifiche dopo il primo intervento salvato
e, se il permesso è concesso, SHALL registrare il token del dispositivo per
l'utente. Un utente MAY avere più dispositivi.

#### Scenario: Attivazione
- **WHEN** Luca concede il permesso alle notifiche
- **THEN** il token viene salvato e il profilo mostra "Promemoria attivi su questo dispositivo"

#### Scenario: Token non più valido
- **WHEN** FCM risponde che un token non è più registrato
- **THEN** il sistema elimina quel token

#### Scenario: Logout
- **WHEN** Luca esce dall'app
- **THEN** il token del dispositivo viene rimosso

### Requirement: Promemoria giornaliero
Per ogni azienda attiva, nei giorni da lunedì a venerdì non festivi, all'orario
impostato dall'azienda, il sistema SHALL
inviare "Non hai ancora registrato il lavoro di oggi" ai dipendenti attivi con
RegistraOre e promemoria attivi che in quella data non hanno interventi né assenze.
Ogni dipendente SHALL riceverne al massimo uno al giorno.

#### Scenario: Ore già registrate
- **WHEN** alle 18:30 Luca ha già un intervento oggi
- **THEN** Luca non riceve il promemoria

#### Scenario: Nessuna registrazione
- **WHEN** alle 18:30 Marco non ha interventi né assenze oggi
- **THEN** Marco riceve la notifica e toccandola apre il modulo di nuovo intervento

#### Scenario: Utente in due aziende
- **WHEN** un utente dipendente di A e di B non ha registrato nulla in nessuna delle due
- **THEN** riceve un promemoria per ciascuna azienda con il nome dell'azienda nel testo

#### Scenario: Promemoria disattivati
- **WHEN** Ahmed ha disattivato i promemoria nel profilo
- **THEN** Ahmed non riceve il promemoria giornaliero

### Requirement: Notifica di proposta di squadra
Alla creazione di una proposta di intervento il sistema SHALL notificare il destinatario.

#### Scenario: Proposta ricevuta
- **WHEN** Luca indica Marco come collega presente
- **THEN** Marco riceve "Luca ti ha indicato da Giulia Verdi (3 h 30): conferma"

### Requirement: Promemoria di chiusura del mese
Il giorno 3 di ogni mese alle 9:00 il sistema SHALL avvisare gli Amministratori di
ogni azienda il cui mese precedente non è Chiuso.

#### Scenario: Novembre ancora aperto
- **WHEN** il 3 dicembre novembre è Aperto o InVerifica
- **THEN** gli Amministratori ricevono "Novembre non è ancora chiuso" che apre la scheda Mese

### Requirement: Endpoint di invio protetto
L'endpoint che esegue gli invii MUST accettare solo richieste di Cloud Scheduler
autenticate con token OIDC del service account configurato.

#### Scenario: Chiamata non autorizzata
- **WHEN** un client chiama `POST /internal/promemoria/esegui` senza token OIDC valido o con un token Firebase
- **THEN** il sistema risponde 401 o 403

### Requirement: Notifiche dei lavori pianificati
Il sistema SHALL notificare al dipendente, su tutti i suoi dispositivi registrati,
l'assegnazione di un lavoro, lo spostamento di data, ora o indirizzo e
l'annullamento o la rimozione dal lavoro, solo per lavori di oggi o futuri. La
notifica SHALL contenere il nome dell'azienda se l'utente è in più aziende e
SHALL aprire l'agenda alla data del lavoro.

#### Scenario: Lavoro assegnato
- **WHEN** l'Amministratore assegna a Luca il lavoro di giovedì alle 8:00 da Giulia Verdi
- **THEN** Luca riceve "Nuovo lavoro: Giulia Verdi · gio 12/12 8:00"

#### Scenario: Lavoro spostato
- **WHEN** l'Amministratore sposta il lavoro a venerdì
- **THEN** Luca e Marco ricevono "Lavoro spostato: Giulia Verdi · ven 13/12 8:00"

#### Scenario: Lavoro annullato o dipendente tolto
- **WHEN** l'Amministratore annulla il lavoro o toglie Marco
- **THEN** il dipendente interessato riceve "Lavoro annullato: Giulia Verdi · gio 12/12"

#### Scenario: Modifica delle sole note
- **WHEN** l'Amministratore cambia solo le note o le attività previste
- **THEN** il sistema non invia notifiche

#### Scenario: Lavoro nel passato
- **WHEN** l'Amministratore registra a posteriori un lavoro di ieri
- **THEN** il sistema non invia notifiche

#### Scenario: Invio non riuscito
- **WHEN** FCM non è raggiungibile durante il salvataggio di un lavoro
- **THEN** il lavoro viene salvato comunque e l'errore viene solo registrato nel log
