# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: Importazione delle categorie di articolo
Il modello delle categorie SHALL avere la colonna Categoria (obbligatoria), con «Categoria» o
«Categoria / Sottocategoria» (al massimo due livelli, 60 caratteri per livello). Una categoria
è già presente se esiste una categoria attiva con lo stesso percorso, senza distinzione di
maiuscole; la categoria superiore mancante SHALL essere creata alla conferma e segnalata
nell'anteprima. Le nuove categorie vanno in coda all'ordine esistente.

#### Scenario: Sottocategoria con superiore mancante
- **WHEN** il file contiene «Rivestimenti / Pannelli» e «Rivestimenti» non esiste
- **THEN** l'anteprima segnala che «Rivestimenti» verrà creata e la conferma crea entrambe

#### Scenario: Categoria già presente
- **WHEN** il file contiene «rivestimenti» e esiste la categoria attiva «Rivestimenti»
- **THEN** la riga è «già presente» e non viene importata

#### Scenario: Più di due livelli
- **WHEN** il file contiene «A / B / C»
- **THEN** la riga è in errore con il motivo e il numero di riga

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
