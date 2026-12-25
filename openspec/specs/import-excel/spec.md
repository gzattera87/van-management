# import-excel Specification

## Purpose
Importazione delle anagrafiche da file Excel, con modello, anteprima e conferma tutto o niente.

## Requirements

### Requirement: Modello Excel per anagrafica
Per ogni anagrafica importabile il sistema SHALL fornire un modello `.xlsx` con le intestazioni,
menu a tendina per i valori fissi e un foglio di istruzioni. Sono importabili dipendenti,
unità di misura, articoli, clienti, fornitori, categorie di articolo, tipi di lavorazione
e aliquote IVA; le change successive MAY aggiungere altre anagrafiche.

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

### Requirement: Importazione delle categorie di articolo
Il modello SHALL avere le colonne obbligatorie Categoria («Categoria» o «Categoria / Sottocategoria», 60 caratteri per livello) e
Prefisso, con le regole della creazione dall'app. Una categoria è già presente se ne esiste una attiva con lo stesso percorso, senza
distinzione di maiuscole. La superiore MUST esistere già o avere una propria riga valida nel file. Le nuove vanno in coda all'ordine.

#### Scenario: Sottocategoria con superiore mancante
- **WHEN** il file contiene «Rivestimenti / Pannelli» e «Rivestimenti» non esiste né ha una sua riga
- **THEN** la riga è in errore e chiede di aggiungere «Rivestimenti» con il suo prefisso

#### Scenario: Superiore nello stesso file
- **WHEN** il file contiene «Rivestimenti / Pannelli» con prefisso `PANN` e, più sotto, «Rivestimenti» con prefisso `RIVEST`
- **THEN** entrambe le righe sono valide e la conferma crea le due categorie

#### Scenario: Superiore non confermata
- **WHEN** si conferma «Rivestimenti / Pannelli» escludendo la riga di «Rivestimenti», che non esiste
- **THEN** il sistema risponde 400 e non crea nulla

#### Scenario: Categoria già presente
- **WHEN** il file contiene «rivestimenti» e esiste la categoria attiva «Rivestimenti»
- **THEN** la riga è «già presente», non viene importata e il prefisso esistente non cambia

#### Scenario: Più di due livelli
- **WHEN** il file contiene «A / B / C»
- **THEN** la riga è in errore con il motivo e il numero di riga

#### Scenario: Prefisso mancante o non valido
- **WHEN** una riga ha il prefisso vuoto oppure `BAT1`
- **THEN** la riga è in errore con il motivo e il numero di riga

#### Scenario: Prefisso di un'altra categoria
- **WHEN** una riga indica un prefisso già usato da un'altra categoria dell'azienda, anche disattivata
- **THEN** la riga è in errore e indica quale categoria lo usa

#### Scenario: Prefisso ripetuto nel file
- **WHEN** due righe del file hanno lo stesso prefisso
- **THEN** la seconda è in errore con il numero della prima

### Requirement: Importazione dei tipi di lavorazione
Il modello dei tipi di lavorazione SHALL avere le colonne Nome, Tariffa oraria e Costo orario
standard (obbligatorie) e Aliquota IVA (codice di un'aliquota attiva; se vuota, la predefinita).
Un tipo è già presente se esiste un tipo attivo con lo stesso nome, senza distinzione di
maiuscole. I valori seguono le regole della creazione dall'app.

#### Scenario: Aliquota non riconosciuta
- **WHEN** una riga indica il codice IVA «XX» che non esiste tra le aliquote attive
- **THEN** la riga è in errore con il motivo e il numero di riga

#### Scenario: Aliquota vuota
- **WHEN** una riga non indica l'aliquota
- **THEN** alla conferma il tipo usa l'aliquota IVA predefinita dell'azienda

#### Scenario: Tariffa mancante
- **WHEN** una riga non ha la tariffa oraria
- **THEN** la riga è in errore e non viene importata

### Requirement: Importazione delle aliquote IVA
Il modello delle aliquote IVA SHALL avere le colonne Codice, Descrizione, Percentuale
(obbligatorie), Natura e Riferimento normativo (obbligatori con percentuale 0, vietata la
natura altrimenti). Un'aliquota è già presente se esiste un'aliquota attiva con lo stesso
codice. Le aliquote importate non sono mai predefinite: la predefinita si cambia dall'app.

#### Scenario: Aliquota a 0 senza natura
- **WHEN** una riga ha percentuale 0 e natura vuota
- **THEN** la riga è in errore con il motivo e il numero di riga

#### Scenario: Codice già presente
- **WHEN** il file contiene il codice «22» e esiste l'aliquota attiva «22»
- **THEN** la riga è «già presente» e non viene importata

#### Scenario: Importazione valida
- **WHEN** l'Amministratore conferma tre righe valide
- **THEN** il sistema crea tre aliquote attive, nessuna predefinita

### Requirement: Permessi per anagrafica importata
Categorie di articolo SHALL essere importabili da Amministratore e Ufficio; tipi di
lavorazione e aliquote IVA SHALL essere importabili solo dall'Amministratore, come la loro
creazione. Le pagine mostrano «Importa da Excel» solo a chi può importare.

#### Scenario: Ufficio e aliquote IVA
- **WHEN** un utente Ufficio chiede modello, anteprima o conferma delle aliquote IVA
- **THEN** il sistema risponde 403

#### Scenario: Ufficio e categorie
- **WHEN** un utente Ufficio scarica il modello delle categorie
- **THEN** riceve il file

#### Scenario: Pulsante nascosto
- **WHEN** l'Ufficio apre l'elenco dei tipi di lavorazione
- **THEN** non vede il pulsante «Importa da Excel»
