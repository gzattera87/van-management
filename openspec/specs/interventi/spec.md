# interventi Specification

## Purpose
Registrazione, modifica, consultazione ed eliminazione degli interventi dei dipendenti presso i clienti, con permessi per ruolo, isolamento per azienda e disattivazione delle anagrafiche già usate.

## Requirements

### Requirement: Registrazione di un intervento
Un dipendente con RegistraOre MUST poter registrare un intervento indicando data,
cliente, indirizzo del cliente, almeno una riga di attività con durata, e
facoltativamente attrezzature con quantità, mezzo, km manuali e note.

#### Scenario: Intervento completo
- **WHEN** Luca registra per oggi presso "Giulia Verdi · Villa": Tosatura prato 2 h, Potatura siepi 1 h 30, Tosaerba 2 h, Conferimento verde 1 viaggio, mezzo "Furgone Ducato"
- **THEN** il sistema salva l'intervento con DipendenteId di Luca e risponde 201
- **AND** nella scheda "Oggi" compare l'intervento e il totale giornaliero diventa 3 h 30

#### Scenario: Nessuna attività
- **WHEN** un dipendente salva un intervento senza righe di attività
- **THEN** il sistema risponde 400 con "Indica almeno un'attività"

#### Scenario: Durata non multipla del passo
- **WHEN** con passo 15 minuti un dipendente salva una riga di 50 minuti
- **THEN** il sistema risponde 400

#### Scenario: Indirizzo di un altro cliente
- **WHEN** la richiesta indica un IndirizzoClienteId che non appartiene al ClienteId
- **THEN** il sistema risponde 400

#### Scenario: Riferimento a un'altra azienda
- **WHEN** la richiesta indica un cliente, un'attività, un'attrezzatura o un mezzo di un'altra azienda
- **THEN** il sistema risponde 400 indicando il campo, come se l'entità non esistesse

#### Scenario: Anagrafica disattivata
- **WHEN** un nuovo intervento usa un'attività, un'attrezzatura, un mezzo, un cliente o un indirizzo disattivato
- **THEN** il sistema risponde 400 indicando il campo

#### Scenario: Data futura
- **WHEN** un Operatore registra un intervento con data di domani
- **THEN** il sistema risponde 400 con "Non puoi registrare lavori futuri"

#### Scenario: Giornata troppo lunga
- **WHEN** il totale delle ore del dipendente in quella data supererebbe 16 ore
- **THEN** il sistema risponde 400
- **AND** sopra le 10 ore salva ma l'app mostra l'avviso "Più di 10 ore oggi: controlla"

#### Scenario: Più interventi nello stesso giorno
- **WHEN** un dipendente registra nella stessa data un intervento da "Giulia Verdi" e uno dal "Condominio Le Rose"
- **THEN** entrambi vengono salvati e la scheda "Oggi" li elenca con il totale complessivo

### Requirement: Solo i propri interventi per l'Operatore
Un Operatore MUST poter leggere, modificare ed eliminare solo interventi con il
proprio DipendenteId; il DipendenteId di un intervento creato da un Operatore
SHALL essere sempre il suo, qualunque valore invii il client.

#### Scenario: Lettura di un intervento altrui
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/interventi/{id}` di un intervento di un collega
- **THEN** il sistema risponde 404

#### Scenario: Intervento di un'altra azienda
- **WHEN** un Amministratore dell'azienda A chiama `admin/interventi/{id}` con l'Id di un intervento dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Tentativo di registrare per un collega
- **WHEN** un Operatore invia un intervento con `dipendenteId` di un collega
- **THEN** il sistema ignora il campo e salva l'intervento a nome dell'Operatore

#### Scenario: Importi non esposti
- **WHEN** un Operatore legge i propri interventi
- **THEN** la risposta non contiene tariffe, costi, km addebitati né importi

### Requirement: Modifica ed eliminazione
Il dipendente MUST poter modificare ed eliminare i propri interventi finché il mese
è aperto; l'Amministratore MUST poterlo fare per qualunque dipendente finché il mese
non è chiuso. Ogni modifica SHALL ricalcolare gli importi con i prezzi in vigore.

#### Scenario: Correzione della durata
- **WHEN** Luca porta la Tosatura da 2 h a 2 h 30 in un mese aperto
- **THEN** il sistema salva, ricalcola gli importi e aggiorna ModificatoDaId e ModificatoIl

#### Scenario: Mese non modificabile
- **WHEN** un dipendente modifica o elimina un intervento di un mese non aperto
- **THEN** il sistema risponde 409 con "Il mese è chiuso alle modifiche"

### Requirement: Inserimento per conto di un dipendente
L'Amministratore MUST poter registrare un intervento per qualunque dipendente con RegistraOre.

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore indica `dipendenteId` di un dipendente di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Ore dimenticate
- **WHEN** l'Amministratore registra un intervento indicando `dipendenteId` di Luca
- **THEN** l'intervento appartiene a Luca e CreatoDaId è l'Amministratore
- **AND** Luca lo vede nel proprio Storico

### Requirement: Consultazione
Il dipendente SHALL vedere i propri interventi per giorno (scheda Oggi) e per mese
(scheda Storico, con totale ore per giorno e per mese). L'Amministratore SHALL
vedere tutti gli interventi filtrando per mese, dipendente e cliente, con gli importi.
Lo Storico MUST permettere di aprire anche i mesi futuri e di toccare i giorni futuri,
che si aprono nella scheda Oggi, così da vedere e registrare le assenze pianificate.

#### Scenario: Storico del mese
- **WHEN** Luca apre lo Storico di novembre
- **THEN** vede i giorni con interventi, le ore di ciascun giorno, i clienti e il totale ore del mese

#### Scenario: Vista amministrativa
- **WHEN** l'Amministratore filtra novembre e il cliente "Giulia Verdi"
- **THEN** vede tutti gli interventi di tutti i dipendenti presso quel cliente con importi e totale

#### Scenario: Mese futuro
- **WHEN** a dicembre Luca, nello Storico, tocca "mese successivo" due volte
- **THEN** vede febbraio con i giorni delle sue assenze già registrate colorati per tipo e il totale ore del mese a 0 h

#### Scenario: Giorno futuro dallo Storico
- **WHEN** Luca tocca nello Storico un giorno della settimana prossima
- **THEN** si apre la scheda Oggi su quel giorno, dove può registrare un'assenza

### Requirement: Anagrafiche usate non cancellabili
Il sistema MUST disattivare invece di cancellare cliente, indirizzo, attività,
attrezzatura, mezzo o dipendente referenziati da almeno un intervento.

#### Scenario: Cancellazione di un'attrezzatura usata
- **WHEN** l'Amministratore elimina "Cippatrice" usata in un intervento
- **THEN** il sistema risponde 200 con `{ disattivato: true }` e l'intervento resta invariato

### Requirement: Modificabilità legata allo stato del mese
La creazione, la modifica e l'eliminazione di un intervento SHALL rispettare lo
stato del mese della sua data e, in caso di spostamento di data, anche lo stato
del mese di destinazione.

#### Scenario: Spostamento verso un mese chiuso
- **WHEN** l'Amministratore sposta la data di un intervento da dicembre (aperto) a novembre (chiuso)
- **THEN** il sistema risponde 409

### Requirement: Creazione idempotente
La creazione di un intervento MAY includere `chiaveClient` (UUID); se esiste già un
intervento dello stesso dipendente con quella chiave, il sistema SHALL restituire
quell'intervento con 200 senza crearne un altro.

#### Scenario: Invio ripetuto
- **WHEN** il client invia due volte lo stesso intervento con la stessa `chiaveClient`
- **THEN** la prima risposta è 201, la seconda 200 con lo stesso `id`

#### Scenario: Chiave di un altro dipendente
- **WHEN** un Operatore invia una `chiaveClient` già usata da un collega
- **THEN** il sistema risponde 409 senza rivelare l'intervento del collega

### Requirement: Nessun intervento con data futura
Il sistema MUST rifiutare con 400 "Non puoi registrare lavori futuri" la creazione o la modifica di un
intervento con data successiva a oggi (fuso dell'azienda) e la copia di una giornata verso una data futura,
anche quando le assenze di quella data sono accettate. Il modulo di intervento MUST NOT proporre date future.

#### Scenario: Intervento su un giorno con ferie future
- **WHEN** Luca ha registrato Ferie per lunedì prossimo e prova a registrare un intervento per lunedì prossimo
- **THEN** il sistema risponde 400 con "Non puoi registrare lavori futuri"

#### Scenario: Copia verso il futuro
- **WHEN** un dipendente chiede di copiare la giornata di ieri su domani
- **THEN** il sistema risponde 400 e non crea nulla
