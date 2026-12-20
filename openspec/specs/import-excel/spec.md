# import-excel Specification

## Purpose
Importazione delle anagrafiche da file Excel, con modello, anteprima e conferma tutto o niente.

## Requirements

### Requirement: Modello Excel per anagrafica
Per ogni anagrafica importabile il sistema SHALL fornire un modello `.xlsx` con le intestazioni,
menu a tendina per i valori fissi e un foglio di istruzioni. Sono importabili da subito
dipendenti e unità di misura; le change successive MAY aggiungere altre anagrafiche.

#### Scenario: Scarico del modello
- **WHEN** l'Amministratore scarica il modello delle unità di misura
- **THEN** riceve un file con le colonne Sigla, Descrizione, Decimali e il foglio Istruzioni

#### Scenario: Anagrafica non importabile
- **WHEN** si chiede il modello di un'anagrafica non prevista
- **THEN** il sistema risponde 404

### Requirement: Anteprima senza effetti
Caricando un file il sistema SHALL restituire un'anteprima senza registrare nulla, con ogni riga
Valida, in Errore (con motivi e numero di riga) o Già presente. Le righe SHALL rispettare le
stesse regole dell'inserimento dall'app.

#### Scenario: Riga con più errori
- **WHEN** la riga 5 ha due campi non validi
- **THEN** l'anteprima indica la riga 5 in Errore con entrambi i motivi

#### Scenario: Elemento già presente
- **WHEN** una riga corrisponde a un elemento esistente dell'azienda
- **THEN** la riga è Già presente e l'elemento esistente non cambia

#### Scenario: Numeri scritti all'italiana
- **WHEN** una cella contiene il testo `1.234,50` oppure il numero 1234,5
- **THEN** il sistema legge 1234,50 in entrambi i casi

### Requirement: Validità del file
Il sistema SHALL rifiutare con 400 un file che non è `.xlsx`, supera 5 MB o 2000 righe, o a cui
mancano intestazioni obbligatorie. Le colonne SHALL essere riconosciute per intestazione, in
qualsiasi ordine, e le colonne sconosciute ignorate.

#### Scenario: Colonne riordinate o in più
- **WHEN** il file ha le colonne in un altro ordine e una colonna non prevista
- **THEN** l'anteprima legge le colonne previste e ignora l'altra

#### Scenario: File troppo grande
- **WHEN** si carica un file con 2500 righe
- **THEN** il sistema risponde 400 con il motivo

### Requirement: Conferma tutto o niente
La conferma SHALL rivalidare le righe selezionate e registrarle in un'unica transazione; se una
non è valida SHALL rispondere 400 e non registrare nulla.

#### Scenario: Elemento creato nel frattempo
- **WHEN** tra anteprima e conferma qualcuno crea lo stesso elemento di una riga
- **THEN** la conferma risponde 400 indicando la riga e non crea nulla

### Requirement: Permessi e riservatezza dell'importazione
L'importazione SHALL richiedere gli stessi permessi della creazione dall'app e creare elementi
solo nell'azienda corrente. Il file SHALL NOT essere conservato e i log SHALL NOT contenerne i valori.

#### Scenario: Ufficio che importa dipendenti
- **WHEN** un utente Ufficio chiede modello, anteprima o conferma dei dipendenti
- **THEN** il sistema risponde 403

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è dipendente dell'azienda avvia un'importazione
- **THEN** il sistema risponde 404
