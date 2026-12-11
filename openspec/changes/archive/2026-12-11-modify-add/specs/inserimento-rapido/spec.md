## ADDED Requirements

### Requirement: Aggiunta dalla scheda Oggi
Il pulsante "+" della scheda Oggi SHALL aprire con un solo tocco la schermata di
aggiunta, che MUST avere due schede: "Attività", selezionata all'apertura, con il
modulo di nuovo intervento, e "Ferie o permessi", con il modulo di nuova assenza.
I due moduli MUST restare quelli già in uso, con gli stessi campi e le stesse regole,
per la giornata mostrata in Oggi. Le altre aperture del modulo di intervento MUST NOT
mostrare le schede.

#### Scenario: Registrazione del lavoro
- **WHEN** Luca tocca "+" nella scheda Oggi
- **THEN** si apre subito la schermata di aggiunta sulla scheda "Attività", con il modulo di nuovo intervento per la giornata mostrata

#### Scenario: Ferie o permesso
- **WHEN** Luca tocca "+", sceglie la scheda "Ferie o permessi" e salva "Maltempo, giornata intera"
- **THEN** l'app torna alla scheda Oggi, che mostra "Maltempo" e il messaggio di conferma dell'assenza

#### Scenario: Cambio di scheda senza perdere i dati
- **WHEN** Luca, dopo aver scelto il cliente nella scheda "Attività", passa a "Ferie o permessi" e torna ad "Attività"
- **THEN** il modulo di intervento conserva il cliente scelto

#### Scenario: Apertura da un lavoro pianificato
- **WHEN** Luca tocca "Registra" sulla card di un lavoro pianificato
- **THEN** si apre il modulo di intervento precompilato senza le schede

#### Scenario: Mese non modificabile
- **WHEN** Luca apre la scheda Oggi su una data di un mese in verifica o chiuso
- **THEN** il "+" non è visibile e la schermata di aggiunta non si può aprire
