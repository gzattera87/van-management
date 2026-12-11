# inviti-dipendenti Specification

## Purpose
Far entrare nell'app un dipendente già censito con un invito personale, un link da condividere o un QR code da inquadrare, che collega il suo account a quel dipendente anche se accede con un'email diversa.

## Requirements

### Requirement: Generazione dell'invito per un dipendente
L'Amministratore MUST poter generare un invito per un dipendente attivo non ancora
collegato a un account. L'invito SHALL essere un link `https://<app>/invito/<codice>`
con un codice casuale non indovinabile, valido 7 giorni e usabile una sola volta.
Un dipendente MUST avere al massimo un invito attivo: generarne uno nuovo revoca il precedente.

#### Scenario: Primo invito
- **WHEN** l'Amministratore di "Verde Brianza" genera l'invito per "Luca Bianchi", attivo e non collegato
- **THEN** il sistema risponde 201 con `link`, `scadeIl` (7 giorni dopo) e `creatoIl`

#### Scenario: Nuovo invito che sostituisce il precedente
- **WHEN** l'Amministratore genera un secondo invito per Luca mentre il primo è ancora valido
- **THEN** il primo link risponde "Invito non più valido" (410)
- **AND** solo il nuovo link è utilizzabile

#### Scenario: Dipendente già collegato
- **WHEN** l'Amministratore genera l'invito per un dipendente già collegato a un account
- **THEN** il sistema risponde 409 con "Il dipendente ha già un account collegato"

#### Scenario: Dipendente disattivato
- **WHEN** l'Amministratore genera l'invito per un dipendente disattivato
- **THEN** il sistema risponde 409 con "Il dipendente è disattivato"

#### Scenario: Operatore che genera un invito
- **WHEN** un Operatore chiama `POST /api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito`
- **THEN** il sistema risponde 403

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A genera l'invito usando l'Id di un dipendente dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Utente non dipendente dell'azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda A chiama `POST /api/v1/aziende/{idA}/admin/dipendenti/{id}/invito`
- **THEN** il sistema risponde 404

### Requirement: Condivisione dell'invito con link e QR code
La scheda del dipendente SHALL mostrare l'invito attivo con il QR code del link,
la scadenza e i pulsanti "Condividi" e "Copia link". Il QR code MUST essere generato
sul dispositivo, senza inviare il link a servizi esterni.

#### Scenario: Invito mostrato con QR code
- **WHEN** l'Amministratore apre la scheda di Luca e tocca "Invita con link o QR"
- **THEN** l'app genera l'invito e mostra il QR code, il link e "Valido fino al <data>"
- **AND** inquadrando il QR code con la fotocamera di un telefono si apre il link dell'invito

#### Scenario: Condivisione del link
- **WHEN** l'Amministratore tocca "Condividi"
- **THEN** l'app apre la condivisione di sistema con il testo "Ti invito a entrare in <azienda> su green-sheets" e il link
- **AND** dove la condivisione non è disponibile copia il link e mostra "Link copiato"

#### Scenario: Riapertura della scheda con invito attivo
- **WHEN** l'Amministratore riapre la scheda di Luca mentre l'invito è ancora valido
- **THEN** l'app mostra lo stesso invito con il QR code, senza generarne uno nuovo

#### Scenario: Senza connessione
- **WHEN** l'Amministratore tocca "Invita con link o QR" senza connessione
- **THEN** l'app mostra "Serve la connessione per creare l'invito" e non genera nulla

#### Scenario: Lettura dell'invito attivo da parte di un Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/dipendenti/{id}/invito`
- **THEN** il sistema risponde 403

### Requirement: Revoca dell'invito
L'Amministratore MUST poter revocare l'invito attivo di un dipendente. L'invito
SHALL essere revocato anche quando il dipendente viene disattivato o ne cambia l'email.
Un invito revocato MUST smettere subito di funzionare.

#### Scenario: Revoca esplicita
- **WHEN** l'Amministratore tocca "Revoca invito" nella scheda di Luca
- **THEN** il link di Luca risponde 410 e la scheda torna a mostrare "Invita con link o QR"

#### Scenario: Disattivazione del dipendente
- **WHEN** l'Amministratore disattiva Luca con un invito attivo
- **THEN** il link di Luca risponde 410

#### Scenario: Invito già usato
- **WHEN** l'Amministratore revoca un invito già accettato
- **THEN** il sistema risponde 404, perché il dipendente non ha inviti attivi

### Requirement: Apertura del link di invito
Chi apre il link MUST essere autenticato con email verificata. Senza sessione l'app
SHALL ricordare l'invito, passare da login o registrazione e poi tornare all'invito.
L'anteprima SHALL mostrare l'azienda, il nome del dipendente e chi ha invitato,
senza tariffe né email del dipendente.

#### Scenario: Apertura senza sessione
- **WHEN** Luca inquadra il QR code su un telefono senza sessione
- **THEN** l'app mostra la pagina di login
- **AND** dopo l'accesso, anche dopo la verifica dell'email di un nuovo account, mostra l'anteprima dell'invito

#### Scenario: Anteprima
- **WHEN** Luca, autenticato, apre il link valido
- **THEN** l'app mostra "Mario Rossi ti invita in Verde Brianza come Luca Bianchi" con i pulsanti "Accetta" e "Non sono io"
- **AND** la risposta di `GET /api/v1/inviti/{codice}` contiene `aziendaId`, `ragioneSociale`, `nomeDipendente`, `invitanteNome`, `scadeIl`, `giaCollegato` e nessuna tariffa né email

#### Scenario: Dipendente già collegato all'utente che apre il link
- **WHEN** Luca accede con la stessa email scritta nella sua scheda, quindi risulta già collegato, e apre il link ancora valido e non usato
- **THEN** la risposta di `GET /api/v1/inviti/{codice}` ha `giaCollegato` uguale a true
- **AND** l'app mostra "Apri" al posto di "Accetta" e "Non sono io"; toccandolo seleziona l'azienda dell'invito e mostra la scheda iniziale del ruolo
- **AND** per qualunque altro utente lo stesso link risponde 410

#### Scenario: Invito scaduto, revocato o già usato
- **WHEN** un utente apre un link scaduto, revocato o già usato
- **THEN** il sistema risponde 410 e l'app mostra "Invito non più valido: chiedi un nuovo link all'amministratore"

#### Scenario: Codice inesistente
- **WHEN** un utente apre `/invito/<codice>` con un codice che non esiste
- **THEN** il sistema risponde 410, come per un invito non più valido

#### Scenario: Tentativi ripetuti
- **WHEN** lo stesso client chiama `/api/v1/inviti/{codice}` più di 10 volte in un minuto
- **THEN** il sistema risponde 429

### Requirement: Accettazione dell'invito
Accettando un invito valido, l'account SHALL essere collegato al dipendente
dell'invito anche se la sua email è diversa da quella del dipendente; l'email del
dipendente SHALL diventare quella dell'account. Ruolo, tariffe e RegistraOre MUST
restare invariati. L'invito SHALL risultare usato.

#### Scenario: Accettazione con un'email diversa
- **WHEN** Luca, con l'account `luca.b.92@gmail.com`, accetta l'invito del dipendente "Luca Bianchi" censito come `luca.bianchi@gmail.com`
- **THEN** il dipendente risulta collegato all'account di Luca con email `luca.b.92@gmail.com`
- **AND** l'invito risulta usato e il link risponde 410
- **AND** l'app seleziona "Verde Brianza" come azienda corrente e mostra la scheda iniziale del ruolo

#### Scenario: Ruolo e tariffe invariati
- **WHEN** Luca accetta l'invito di un dipendente Operatore con CostoOrario 32,00
- **THEN** Luca accede come Operatore e il CostoOrario resta 32,00

#### Scenario: Account già dipendente della stessa azienda
- **WHEN** un utente già collegato a un altro dipendente di "Verde Brianza" accetta l'invito di Luca
- **THEN** il sistema risponde 409 con "Il tuo account è già collegato a un altro dipendente di questa azienda"
- **AND** l'invito resta utilizzabile

#### Scenario: Email dell'account già usata da un altro dipendente
- **WHEN** l'email dell'account è già quella di un altro dipendente di "Verde Brianza"
- **THEN** il sistema risponde 409 e l'invito resta utilizzabile

#### Scenario: Due accettazioni contemporanee
- **WHEN** due account diversi accettano lo stesso invito nello stesso momento
- **THEN** solo uno viene collegato e l'altro riceve 410

#### Scenario: Invito rifiutato
- **WHEN** Luca tocca "Non sono io"
- **THEN** l'invito resta utilizzabile e l'app torna alla scheda iniziale, o alla pagina "Account non abilitato" se l'utente non ha aziende

#### Scenario: Dipendente disattivato dopo la generazione
- **WHEN** un utente accetta l'invito di un dipendente nel frattempo disattivato
- **THEN** il sistema risponde 410

#### Scenario: Effetto immediato sull'accesso
- **WHEN** Luca ha appena accettato l'invito
- **THEN** le API di "Verde Brianza" gli rispondono senza attendere un nuovo login
