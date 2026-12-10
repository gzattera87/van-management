# sblocco-biometrico Specification

## Purpose
Proteggere l'app sul dispositivo con l'impronta o il volto: sopra una sessione già aperta,
l'app si blocca all'apertura e dopo un periodo in background e si sblocca con la biometria
del dispositivo, senza chiedere di nuovo la password e anche senza rete.

## Requirements

### Requirement: Disponibilità dello sblocco biometrico
L'app SHALL mostrare l'opzione "Sblocco con impronta o volto" nel menu laterale solo se il
browser o il dispositivo dispone di un autenticatore integrato con verifica dell'utente
(impronta, volto o equivalente del sistema). Altrimenti l'opzione MUST NOT comparire.

#### Scenario: Telefono con impronta
- **WHEN** Luca apre il menu laterale su un telefono con il sensore d'impronta configurato
- **THEN** vede l'interruttore "Sblocco con impronta o volto", spento

#### Scenario: Computer senza biometria
- **WHEN** l'Amministratore apre il menu su un PC senza autenticatore integrato
- **THEN** l'opzione non compare e l'app si comporta come prima

### Requirement: Attivazione per dispositivo
Attivando l'opzione, l'app SHALL chiedere subito la conferma biometrica e, se riuscita,
registrare sul dispositivo una credenziale legata all'account corrente. L'impostazione
MUST valere solo per quel dispositivo e quell'account e MUST NOT essere inviata al server.

#### Scenario: Attivazione riuscita
- **WHEN** Luca accende l'interruttore e conferma con l'impronta
- **THEN** l'interruttore resta acceso e l'app conferma "Sblocco con impronta attivo su questo dispositivo"

#### Scenario: Attivazione annullata
- **WHEN** Luca accende l'interruttore ma annulla la richiesta del sistema
- **THEN** l'interruttore torna spento e l'app non si blocca alle aperture successive

#### Scenario: Altro dispositivo dello stesso utente
- **WHEN** Luca ha attivato lo sblocco sul telefono e apre l'app sul tablet
- **THEN** sul tablet l'app non è bloccata e l'interruttore è spento

#### Scenario: Altro account sullo stesso dispositivo
- **WHEN** Luca esce e sullo stesso telefono accede Marco
- **THEN** l'app di Marco non è bloccata e l'interruttore è spento

### Requirement: Blocco all'apertura e dopo il background
Con lo sblocco attivo e una sessione aperta, l'app SHALL mostrare la schermata "App
bloccata" all'apertura e quando torna in primo piano dopo almeno 5 minuti in background.
La schermata MUST coprire tutti i contenuti, inclusi menu e dati, finché non è sbloccata.

#### Scenario: Riapertura dell'app
- **WHEN** Luca riapre la PWA con lo sblocco attivo
- **THEN** vede la schermata "App bloccata" con il pulsante "Sblocca" e nessun dato dei clienti o degli interventi

#### Scenario: Ritorno dopo una breve pausa
- **WHEN** Luca passa alla fotocamera per 2 minuti e torna all'app
- **THEN** l'app non si blocca e mostra la stessa pagina di prima

#### Scenario: Ritorno dopo una pausa lunga
- **WHEN** l'app resta in background per 10 minuti e Luca torna all'app
- **THEN** l'app mostra la schermata "App bloccata"

### Requirement: Sblocco con la biometria
Dalla schermata di blocco l'app SHALL chiedere la conferma biometrica (automaticamente
all'apparire e con il pulsante "Sblocca"); se riuscita, SHALL mostrare la pagina su cui
l'utente si trovava, con i dati non salvati intatti. Lo sblocco MUST funzionare senza rete.

#### Scenario: Sblocco riuscito
- **WHEN** Luca, bloccato mentre compilava un nuovo intervento, conferma con l'impronta
- **THEN** l'app torna al modulo dell'intervento con i campi già compilati

#### Scenario: Sblocco senza rete
- **WHEN** Luca è in un giardino senza copertura e conferma con l'impronta
- **THEN** l'app si sblocca e mostra la barra "Offline" con i dati salvati

#### Scenario: Biometria non riconosciuta o annullata
- **WHEN** la conferma biometrica fallisce o viene annullata
- **THEN** l'app resta bloccata, mostra "Sblocco non riuscito: riprova" e il pulsante "Sblocca"

### Requirement: Uscita dalla schermata di blocco
La schermata di blocco SHALL offrire "Esci dall'account", che chiude la sessione come
"Esci" del menu, con lo stesso avviso se ci sono interventi non ancora inviati, e porta
alla schermata di login, da cui si può rientrare con Google o email e password.

#### Scenario: Impronta non disponibile
- **WHEN** Luca non riesce a sbloccare (es. sensore guasto) e sceglie "Esci dall'account"
- **THEN** l'app chiude la sessione e mostra la schermata di login

#### Scenario: Uscita con interventi in coda
- **WHEN** Luca sceglie "Esci dall'account" con 2 interventi non ancora inviati
- **THEN** l'app chiede conferma "2 interventi non ancora inviati andranno persi"
- **AND** scegliendo "Annulla" resta sulla schermata di blocco

### Requirement: Disattivazione e rimozione
L'utente SHALL poter spegnere l'opzione dal menu; da quel momento l'app MUST NOT
bloccarsi. L'uscita dall'account MUST rimuovere l'impostazione dal dispositivo.

#### Scenario: Disattivazione dal menu
- **WHEN** Luca spegne l'interruttore "Sblocco con impronta o volto"
- **THEN** alla riapertura successiva l'app mostra direttamente la scheda iniziale

#### Scenario: Nuovo accesso dopo l'uscita
- **WHEN** Luca esce dall'account e accede di nuovo
- **THEN** l'app non è bloccata e l'interruttore è spento

### Requirement: Nessun effetto sui dati e sui permessi
Lo sblocco biometrico MUST NOT cambiare i dati che l'utente vede né i suoi permessi:
non sostituisce il token di accesso e le API continuano a richiedere il JWT Firebase.

#### Scenario: Operatore dopo lo sblocco
- **WHEN** un Operatore sblocca l'app con l'impronta
- **THEN** vede le stesse schede e gli stessi dati di prima, senza prezzi né interventi altrui

#### Scenario: Sessione Firebase scaduta
- **WHEN** l'utente sblocca l'app ma la sessione Firebase non è più valida
- **THEN** l'app mostra la schermata di login come senza sblocco biometrico
