# import-excel Specification

## Purpose

Inserire in un colpo solo molti elementi delle anagrafiche dell'azienda (clienti con indirizzi,
dipendenti, tipi di attività, attrezzature, mezzi) scaricando un modello Excel, compilandolo e
ricaricandolo, con anteprima, validazione e conferma.

## Requirements

### Requirement: Modello Excel per anagrafica
L'Amministratore MUST poter scaricare un modello `.xlsx` per ciascuna anagrafica: clienti,
dipendenti, tipi di attività, unità di misura, attrezzature e mezzi. Il modello SHALL avere un
foglio dati con le intestazioni delle colonne dell'anagrafica, menu a tendina per i valori a
scelta fissa e un foglio di istruzioni con formati, campi obbligatori e limiti.

#### Scenario: Scarico del modello dei mezzi
- **WHEN** l'Amministratore apre "Importa da Excel" dal segmento Mezzi e tocca "Scarica il modello"
- **THEN** riceve `modello-mezzi.xlsx` con le colonne Nome, Targa, Costo al km e il foglio Istruzioni

#### Scenario: Colonne del modello clienti
- **WHEN** l'Amministratore scarica il modello dei clienti
- **THEN** il foglio ha le colonne Nome, Tipo, Partita IVA, Codice fiscale, Codice SDI, PEC,
  Email, Telefono, Addebita trasferta, Note, Etichetta indirizzo, Via, CAP, Comune, Provincia,
  Note accesso

#### Scenario: Menu a tendina
- **WHEN** l'Amministratore scarica i modelli di clienti, dipendenti e attrezzature
- **THEN** Tipo propone Privato, Azienda, Condominio, Ente; Ruolo propone Amministratore e
  Operatore; Tipo costo propone Orario e Unitario; Addebita trasferta e Registra ore propongono Sì e No

#### Scenario: Modello delle unità di misura
- **WHEN** l'Amministratore apre "Importa da Excel" dal segmento Unità e scarica il modello
- **THEN** riceve `modello-unita-misura.xlsx` con le colonne Sigla, Descrizione e il foglio Istruzioni

#### Scenario: Anagrafica sconosciuta
- **WHEN** viene richiesto il modello di un'anagrafica non prevista (es. `importazioni/interventi/modello`)
- **THEN** il sistema risponde 404

### Requirement: Accesso riservato all'Amministratore dell'azienda
Modello, anteprima e conferma SHALL essere disponibili solo all'Amministratore dell'azienda
indicata nella rotta. Gli elementi importati SHALL appartenere sempre all'azienda corrente.

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda richiede il modello, l'anteprima o la conferma
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore dell'azienda chiama modello, anteprima o conferma dell'importazione
- **THEN** il sistema risponde 403 e non restituisce tariffe né costi

#### Scenario: Elementi creati nell'azienda corrente
- **WHEN** l'Amministratore delle aziende A e B conferma un'importazione di mezzi sulla rotta di A
- **THEN** i mezzi sono creati solo in A e non compaiono nell'elenco di B

#### Scenario: Già presente solo nella stessa azienda
- **WHEN** il file contiene il tipo di attività "Potatura" che esiste solo nell'azienda B e si importa in A
- **THEN** la riga è Valida e "Potatura" viene creata in A

### Requirement: Anteprima senza effetti
Caricando un modello compilato, il sistema SHALL restituire un'anteprima senza registrare
nulla. Ogni elemento SHALL avere stato Valido, Errore (con i motivi e il numero di riga del
file) o Già presente, e il riepilogo SHALL indicare quanti sono in ciascuno stato. Le righe
completamente vuote sono ignorate.

#### Scenario: File valido
- **WHEN** l'Amministratore carica il modello dei tipi di attività con 8 righe corrette
- **THEN** l'anteprima mostra 8 elementi Validi
- **AND** nessun tipo di attività è stato ancora creato

#### Scenario: Riga con più errori
- **WHEN** la riga 5 del modello dipendenti ha email "mario@" e Registra ore "Sì" senza costo orario
- **THEN** l'anteprima indica la riga 5 in Errore con i due motivi

#### Scenario: Righe vuote
- **WHEN** il file ha righe compilate intervallate da righe completamente vuote
- **THEN** le righe vuote non compaiono nell'anteprima e i numeri di riga restano quelli del file

### Requirement: Regole di validità delle righe
Ogni riga SHALL rispettare le stesse regole dell'inserimento dall'app per quell'anagrafica
(campi obbligatori, lunghezze, partita IVA e codice fiscale, CAP e provincia, email, tariffe e
costi non negativi con al massimo due decimali, tre per il costo al km). I valori a scelta
fissa sono riconosciuti senza distinzione di maiuscole/minuscole e spazi ai bordi; se vuoti
valgono i predefiniti dell'app.

#### Scenario: Costo orario obbligatorio
- **WHEN** una riga del modello dipendenti ha Registra ore "Sì" e Costo orario vuoto
- **THEN** la riga è in Errore con il motivo "Il costo orario è obbligatorio per chi registra le ore"

#### Scenario: Unità di misura per costo unitario
- **WHEN** una riga del modello attrezzature ha Tipo costo "Unitario" e Unità di misura vuota
- **THEN** la riga è in Errore
- **AND** con Tipo costo "Orario" l'unità di misura è ignorata e vale "h"

#### Scenario: Partita IVA errata
- **WHEN** una riga del modello clienti ha Partita IVA "12345678901" con carattere di controllo errato
- **THEN** la riga è in Errore con il motivo "Partita IVA non valida"

#### Scenario: Valori predefiniti
- **WHEN** una riga del modello clienti ha Tipo e Addebita trasferta vuoti
- **THEN** il cliente è Privato con addebito della trasferta

#### Scenario: Valore fuori elenco
- **WHEN** una riga del modello dipendenti ha Ruolo "Capo"
- **THEN** la riga è in Errore con il motivo "Ruolo non valido: Amministratore o Operatore"

#### Scenario: Numeri letti come in Excel
- **WHEN** la cella Costo contiene un vero numero di Excel oppure il testo `1.234,50`
- **THEN** il sistema legge 1234,50 in entrambi i casi
- **AND** un costo di `12,345` è in Errore per i troppi decimali

### Requirement: Elementi già presenti
Una riga che corrisponde a un elemento esistente dell'azienda SHALL essere Già presente: non
viene importata né aggiorna l'esistente. Corrispondenza: tipi di attività e attrezzature per
nome tra gli attivi; unità di misura per sigla tra le attive; mezzi per targa o, senza targa,
per nome tra gli attivi; dipendenti per email (anche disattivati); clienti per partita IVA,
codice fiscale o nome (anche disattivati).

#### Scenario: Attrezzatura esistente
- **WHEN** il file contiene "Decespugliatore" e l'azienda ha già l'attrezzatura attiva "decespugliatore "
- **THEN** la riga è Già presente e l'attrezzatura esistente non cambia costo

#### Scenario: Unità di misura esistente
- **WHEN** il modello delle unità contiene "Sacco" e l'azienda ha già l'unità attiva "sacco"
- **THEN** la riga è Già presente e l'unità esistente non cambia descrizione

#### Scenario: Dipendente disattivato con la stessa email
- **WHEN** il file contiene l'email di un dipendente disattivato
- **THEN** la riga è Già presente e il dipendente resta disattivato

#### Scenario: Cliente riconosciuto dalla partita IVA
- **WHEN** il file contiene "Verdi S.r.l." con la partita IVA di un cliente esistente chiamato "Verdi srl"
- **THEN** l'elemento è Già presente e il cliente esistente non riceve nuovi indirizzi

#### Scenario: Ripetizione nello stesso file
- **WHEN** due righe del modello mezzi hanno la stessa targa
- **THEN** la seconda è in Errore con il motivo "Ripetuto alla riga N"

### Requirement: Clienti con più indirizzi
Nel modello clienti ogni riga SHALL descrivere un indirizzo: le righe con lo stesso nome
(senza distinzione di maiuscole, accenti e spazi ai bordi) formano un unico cliente, i cui dati
si leggono dalla prima riga. Il primo indirizzo del cliente SHALL essere il predefinito.

#### Scenario: Cliente con due indirizzi
- **WHEN** le righe 2 e 3 hanno nome "Condominio Aurora" e indirizzi diversi
- **THEN** l'anteprima mostra un cliente con due indirizzi (righe 2 e 3) e la conferma crea un
  cliente con l'indirizzo della riga 2 predefinito

#### Scenario: Dati del cliente in conflitto
- **WHEN** la riga 3 ripete "Condominio Aurora" con una partita IVA diversa da quella della riga 2
- **THEN** il cliente è in Errore con il motivo "Dati del cliente diversi dalla riga 2"

#### Scenario: Indirizzo obbligatorio
- **WHEN** una riga del modello clienti ha Via, CAP, Comune e Provincia vuoti
- **THEN** la riga è in Errore perché un cliente deve avere almeno un indirizzo

### Requirement: Validità del file
Il sistema SHALL rifiutare con 400, indicando il motivo e senza anteprima, un file che non è
`.xlsx`, supera 1 MB o 500 righe di dati, o a cui mancano le intestazioni obbligatorie del
modello. Le colonne SHALL essere riconosciute per intestazione, in qualsiasi ordine.

#### Scenario: Colonne riordinate
- **WHEN** l'Amministratore sposta la colonna Targa prima di Nome nel modello mezzi
- **THEN** l'anteprima legge correttamente entrambe le colonne

#### Scenario: Modello di un'altra anagrafica
- **WHEN** l'Amministratore carica il modello dei mezzi nella pagina di importazione dei dipendenti
- **THEN** il sistema risponde 400 indicando le colonne mancanti (Cognome, Email)

#### Scenario: File troppo grande
- **WHEN** l'Amministratore carica un file `.csv`, un `.xlsx` di 2 MB o uno con 600 righe compilate
- **THEN** il sistema risponde 400 con il motivo

### Requirement: Conferma tutto-o-niente
L'Amministratore MUST poter confermare solo se nessun elemento è in Errore e almeno un elemento
Valido è selezionato. La conferma SHALL rivalidare ogni elemento, anche rispetto agli elementi
già presenti, e registrarli tutti in un'unica transazione; se uno non è valido SHALL rispondere
400 con gli elementi interessati e non registrare nulla.

#### Scenario: Conferma
- **WHEN** l'Amministratore conferma 12 attrezzature valide
- **THEN** il sistema crea 12 attrezzature attive, in coda all'ordine esistente, e mostra "12 attrezzature importate"

#### Scenario: Conferma bloccata da errori
- **WHEN** l'anteprima contiene almeno un elemento in Errore
- **THEN** il pulsante "Importa" è disabilitato e l'Amministratore può correggere il file e ricaricarlo

#### Scenario: Elemento creato nel frattempo
- **WHEN** tra anteprima e conferma un altro amministratore crea il mezzo con la stessa targa di una riga
- **THEN** la conferma risponde 400 indicando quella riga e nessun mezzo viene creato

#### Scenario: Elementi deselezionati
- **WHEN** l'Amministratore deseleziona 2 dei 10 dipendenti validi e conferma
- **THEN** vengono creati solo gli 8 selezionati

### Requirement: Effetti degli elementi importati
Gli elementi importati SHALL essere attivi e uguali a quelli creati dall'app: i dipendenti
importati si collegano all'utente con la stessa email; i clienti importati non sono da
verificare e hanno l'Amministratore come autore. Gli indirizzi importati SHALL avere distanza
da calcolare e l'app SHALL avviarne il calcolo a blocchi dopo la conferma.

#### Scenario: Dipendente con account esistente
- **WHEN** si importa un dipendente con l'email di un utente già registrato
- **THEN** il dipendente è collegato a quell'utente e può accedere all'azienda

#### Scenario: Calcolo delle distanze dopo l'import
- **WHEN** l'Amministratore conferma 30 clienti e la sede dell'azienda è impostata
- **THEN** l'app mostra l'avanzamento del calcolo delle distanze fino a esaurimento degli indirizzi da calcolare

#### Scenario: Sede non impostata
- **WHEN** l'Amministratore conferma clienti e la sede dell'azienda non è impostata
- **THEN** i clienti sono creati con distanza da calcolare e l'app invita a impostare la sede nelle Impostazioni

### Requirement: Riservatezza e disponibilità
Il file caricato SHALL NOT essere conservato oltre l'elaborazione della richiesta e i log SHALL
NOT contenere i valori delle celle. L'importazione richiede la connessione e non è disponibile
offline.

#### Scenario: Offline
- **WHEN** l'Amministratore è offline e apre "Importa da Excel"
- **THEN** l'app indica che l'importazione richiede la connessione e disabilita le azioni

### Requirement: Unità di misura delle attrezzature importate
Nel modello attrezzature la colonna Unità di misura SHALL proporre a tendina le sigle delle
unità attive dell'azienda, escluse le ore. Per un costo Unitario la sigla MUST corrispondere,
senza distinzione di maiuscole e spazi ai bordi, a un'unità attiva diversa da "h"; altrimenti
la riga è in Errore. Le unità non vengono create dall'import delle attrezzature.

#### Scenario: Tendina delle unità
- **WHEN** l'azienda ha le unità attive h, pz, sacco e l'Amministratore scarica il modello attrezzature
- **THEN** la colonna Unità di misura propone pz e sacco

#### Scenario: Sigla riconosciuta
- **WHEN** una riga Unitaria ha Unità di misura " SACCO" e l'azienda ha l'unità attiva "sacco"
- **THEN** la riga è Valida e la conferma crea l'attrezzatura con l'unità "sacco"

#### Scenario: Unità sconosciuta
- **WHEN** una riga Unitaria ha Unità di misura "bancale" e l'azienda non ha un'unità attiva "bancale"
- **THEN** la riga è in Errore con il motivo "Unità di misura sconosciuta: bancale"
- **AND** la conferma non crea l'unità "bancale"

#### Scenario: Unità di un'altra azienda
- **WHEN** una riga Unitaria indica "bancale", che esiste solo come unità dell'azienda B, e si importa in A
- **THEN** la riga è in Errore con il motivo "Unità di misura sconosciuta: bancale"

#### Scenario: Unità disattivata nel frattempo
- **WHEN** dopo l'anteprima l'unità "sacco" viene disattivata e l'Amministratore conferma una riga che la usa
- **THEN** il sistema risponde 400 indicando la riga e non registra nulla
