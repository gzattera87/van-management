# articoli Specification

## Purpose
Anagrafica unica di materiali, servizi e assiemi, con categorie, prezzi di listino, costi e importazione.

## Requirements

### Requirement: Anagrafica degli articoli
Amministratore e Ufficio MUST poter gestire articoli con descrizione, tipo (Materiale, Servizio, Assieme), categoria, unità di
misura, prezzo di listino, costo, aliquota IVA, peso, gestione a magazzino e scorta minima. Il codice è unico nell'azienda e lo
assegna il sistema. La categoria MUST essere indicata alla creazione e MUST NOT essere tolta in seguito; un articolo che ne era
già privo SHALL restare modificabile.

#### Scenario: Nuovo materiale
- **WHEN** l'Ufficio crea "Batteria litio 100 Ah" nella categoria "Batterie" con prefisso `BATT`, pz, listino 890,00, costo 610,00
- **THEN** l'articolo è attivo, ha un codice che inizia con `BATT` e mostra un margine del 31,46%

#### Scenario: Codice duplicato
- **WHEN** si creano più articoli, anche con la stessa descrizione di uno esistente o disattivato
- **THEN** ognuno riceve un codice diverso da tutti quelli dell'azienda

#### Scenario: Articolo senza categoria
- **WHEN** si crea un articolo senza categoria
- **THEN** il sistema risponde 400 e nessun numero è consumato

#### Scenario: Categoria tolta
- **WHEN** si modifica un articolo con categoria indicando nessuna categoria
- **THEN** il sistema risponde 400

#### Scenario: Articolo precedente senza categoria
- **WHEN** si cambia il prezzo di un articolo che non ha mai avuto una categoria
- **THEN** la modifica è salvata e il codice non cambia

#### Scenario: Costo sconosciuto
- **WHEN** si salva un articolo senza costo
- **THEN** l'articolo è salvato e il margine è indicato come non disponibile

#### Scenario: Servizio a magazzino
- **WHEN** si salva un Servizio con gestione a magazzino attiva
- **THEN** il sistema risponde 400

#### Scenario: Riferimento a un'altra azienda
- **WHEN** si salva un articolo con la categoria di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Articolo di un'altra azienda
- **WHEN** si apre l'articolo di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/gestione/articoli`
- **THEN** il sistema risponde 403 e non riceve prezzi né costi

### Requirement: Eliminazione degli articoli
Un articolo usato SHALL essere disattivato, uno mai usato SHALL essere cancellato. Un articolo
disattivato MUST NOT essere proposto nei nuovi documenti.

#### Scenario: Articolo già usato
- **WHEN** si elimina un articolo presente in un documento
- **THEN** l'articolo è disattivato e il documento non cambia

#### Scenario: Articolo mai usato
- **WHEN** si elimina un articolo mai usato
- **THEN** il sistema risponde 204 e l'articolo non esiste più

### Requirement: Categorie di articolo
Amministratore e Ufficio MUST poter creare categorie e sottocategorie, su due livelli al massimo. Ogni categoria e ogni
sottocategoria MUST avere un prefisso da 1 a 6 lettere dalla A alla Z, salvato in maiuscolo e unico nell'azienda, anche rispetto
alle categorie disattivate.

#### Scenario: Terzo livello
- **WHEN** si crea una categoria sotto una sottocategoria
- **THEN** il sistema risponde 400

#### Scenario: Filtro per categoria
- **WHEN** si filtra l'elenco per "Impianto elettrico"
- **THEN** compaiono anche gli articoli delle sue sottocategorie

#### Scenario: Prefisso mancante
- **WHEN** si salva una categoria senza prefisso
- **THEN** il sistema risponde 400

#### Scenario: Prefisso non valido
- **WHEN** si salva una categoria con prefisso `BATTERIE`, `BAT1` o `CAFFÈ`
- **THEN** il sistema risponde 400

#### Scenario: Prefisso in minuscolo
- **WHEN** si crea una categoria con prefisso `batt`
- **THEN** la categoria è salvata con prefisso `BATT`

#### Scenario: Prefisso duplicato
- **WHEN** si salva una categoria con il prefisso di un'altra, anche disattivata o scritto con maiuscole diverse
- **THEN** il sistema risponde 409 indicando la categoria che lo usa

#### Scenario: Stesso prefisso in aziende diverse
- **WHEN** due aziende creano ciascuna una categoria con prefisso `BATT`
- **THEN** entrambe sono salvate

#### Scenario: Prefissi creati insieme
- **WHEN** due utenti salvano nello stesso momento due categorie con lo stesso prefisso
- **THEN** una è salvata e l'altra riceve 409

#### Scenario: Operatore e categorie
- **WHEN** un Operatore prova a creare una categoria
- **THEN** il sistema risponde 403

### Requirement: Aggiornamento del listino in percentuale
Amministratore e Ufficio MUST poter variare in percentuale i prezzi di tutti gli articoli attivi
o di una categoria, scegliendo l'arrotondamento e vedendo prima l'anteprima.

#### Scenario: Aumento con arrotondamento
- **WHEN** si chiede +5% con arrotondamento a 0,50 su un articolo da 12,40 €
- **THEN** l'anteprima propone 13,00 € e nessun prezzo è ancora cambiato

#### Scenario: Prezzi cambiati dopo l'anteprima
- **WHEN** un prezzo cambia tra anteprima e conferma
- **THEN** la conferma risponde 409 e nessun prezzo cambia

#### Scenario: Documenti esistenti
- **WHEN** si applica l'aggiornamento
- **THEN** i prezzi nei documenti già creati restano invariati

### Requirement: Importazione degli articoli
Il sistema SHALL permettere di importare articoli da Excel. Il modello MUST NOT avere la colonna Codice: il codice è assegnato
alla conferma, nell'ordine delle righe. La categoria è obbligatoria e MUST esistere già tra quelle attive. Ogni riga valida
SHALL creare un articolo nuovo: il sistema MUST NOT segnare righe come "Già presente" in base alla descrizione.

#### Scenario: Codici assegnati alla conferma
- **WHEN** si confermano tre articoli della categoria `BATT`, che ha già dato il numero 5
- **THEN** ricevono, nell'ordine del file, `BATT0000000006`, `BATT0000000007` e `BATT0000000008`

#### Scenario: Categoria nuova
- **WHEN** il file contiene la categoria "Riscaldamento", non presente
- **THEN** la riga è in Errore con il motivo e nessuna categoria viene creata

#### Scenario: Categoria vuota
- **WHEN** una riga non indica la categoria
- **THEN** la riga è in Errore con il motivo e il numero di riga

#### Scenario: Unità sconosciuta
- **WHEN** una riga usa un'unità non attiva nell'azienda
- **THEN** la riga è in Errore con il motivo "Unità di misura sconosciuta"

#### Scenario: File caricato due volte
- **WHEN** si carica di nuovo un file già importato
- **THEN** le righe sono valide e la conferma crea nuovi articoli con nuovi codici

#### Scenario: Descrizione ripetuta nel file
- **WHEN** il file contiene "DOCCINO ESTERNO" e "Doccino esterno"
- **THEN** entrambe le righe sono valide e creano due articoli con codici diversi

#### Scenario: Conferma non riuscita
- **WHEN** la conferma è rifiutata perché una riga non è più valida
- **THEN** nessun articolo è creato e nessun numero è consumato

### Requirement: Costo aggiornato dai carichi
Per gli articoli gestiti a magazzino il costo SHALL diventare il costo medio ponderato dopo ogni carico. Distinte e preventivi
nuovi SHALL usare il valore aggiornato; i documenti esistenti MUST NOT cambiare.

#### Scenario: Carico a un prezzo più alto
- **WHEN** un carico porta il costo medio da 610,00 € a 620,00 €
- **THEN** l'articolo mostra costo 620,00 € e i preventivi già creati mantengono 610,00 €

#### Scenario: Disattivare la gestione a magazzino
- **WHEN** si toglie la gestione a magazzino a un articolo con giacenza diversa da zero
- **THEN** il sistema risponde 409

### Requirement: Codice articolo automatico
Alla creazione il sistema SHALL assegnare all'articolo il codice formato dal prefisso della sua categoria e dal numero successivo
di quella categoria, su 10 cifre riempite a sinistra con zeri, senza separatori. Ogni categoria e sottocategoria ha il proprio
numeratore, che parte da 1. Il codice MUST NOT essere scelto né modificato dall'utente, e un numero assegnato MUST NOT essere
riusato.

#### Scenario: Primo articolo della categoria
- **WHEN** si crea il primo articolo di una categoria con prefisso `ELETTR`
- **THEN** il codice è `ELETTR0000000001`

#### Scenario: Numeratori separati
- **WHEN** la categoria `ELETTR` ha già 12 articoli e si crea il primo della categoria `BATT`
- **THEN** il codice è `BATT0000000001`

#### Scenario: Sottocategoria
- **WHEN** si crea un articolo in "Batterie" (`BATT`), sotto "Impianto elettrico" (`ELETTR`)
- **THEN** il codice inizia con `BATT`

#### Scenario: Creazioni contemporanee
- **WHEN** due utenti creano nello stesso momento un articolo nella stessa categoria
- **THEN** entrambi sono salvati con numeri diversi e consecutivi

#### Scenario: Creazione non riuscita
- **WHEN** la creazione è rifiutata per un dato non valido
- **THEN** il numero non è consumato e va all'articolo successivo

#### Scenario: Articolo eliminato
- **WHEN** si elimina l'articolo `BATT0000000003`, mai usato, e se ne crea un altro nella stessa categoria
- **THEN** il nuovo codice è `BATT0000000004`

#### Scenario: Codice già esistente
- **WHEN** il codice successivo è già di un articolo creato prima della numerazione automatica
- **THEN** il sistema passa al primo numero libero

#### Scenario: Codice inviato dal client
- **WHEN** una richiesta di creazione o modifica contiene un codice
- **THEN** il valore è ignorato

#### Scenario: Cambio di categoria
- **WHEN** si sposta l'articolo `BATT0000000001` in un'altra categoria
- **THEN** il codice resta `BATT0000000001`

### Requirement: Segnalazione di articoli simili
Mentre Amministratore o Ufficio scrive la descrizione di un nuovo articolo, il sistema SHALL mostrare fino a 10 articoli
dell'azienda, anche disattivati, la cui descrizione contiene almeno metà delle parole scritte, senza distinzione di maiuscole e
accenti e a partire da quelli con più parole in comune. Le parole con meno di 3 caratteri non contano. La segnalazione MUST NOT
impedire il salvataggio.

#### Scenario: Descrizione simile
- **WHEN** esiste "Boiler Quick 20L" e si scrive "Boiler Quik 20L"
- **THEN** la scheda mostra "Boiler Quick 20L" con codice, categoria e prezzo base

#### Scenario: Maiuscole diverse
- **WHEN** esiste "Doccino esterno" e si scrive "DOCCINO ESTERNO"
- **THEN** la scheda mostra "Doccino esterno"

#### Scenario: Ordine di pertinenza
- **WHEN** esistono "Lavandino bagno" e "Lavandino" e si scrive "Lavandino bagno"
- **THEN** "Lavandino bagno" compare per primo

#### Scenario: Troppo diverso
- **WHEN** esiste "Finestra scorrevole" e si scrive "Finestra laterale portellone posteriore"
- **THEN** "Finestra scorrevole" non compare

#### Scenario: Testo troppo corto
- **WHEN** si scrivono solo parole con meno di 3 caratteri
- **THEN** nessun articolo è mostrato

#### Scenario: Articolo disattivato
- **WHEN** l'articolo simile è disattivato
- **THEN** compare con l'indicazione "Disattivato"

#### Scenario: Aprire un articolo simile
- **WHEN** si apre un articolo segnalato
- **THEN** i dati già inseriti nel nuovo articolo non vanno persi

#### Scenario: Proseguire comunque
- **WHEN** si salva il nuovo articolo nonostante la segnalazione
- **THEN** l'articolo è creato con il proprio codice

#### Scenario: Modifica di un articolo
- **WHEN** si modifica la descrizione di un articolo esistente
- **THEN** la segnalazione non compare

#### Scenario: Simili di un'altra azienda
- **WHEN** l'articolo simile appartiene a un'altra azienda
- **THEN** non compare

#### Scenario: Operatore e articoli simili
- **WHEN** un Operatore chiama la ricerca degli articoli simili
- **THEN** il sistema risponde 403 e non riceve prezzi

### Requirement: Prefisso usato non modificabile
Il prefisso di una categoria SHALL essere modificabile finché non è stato usato in un codice; dopo, il sistema MUST rifiutare la
modifica.

#### Scenario: Prefisso mai usato
- **WHEN** si cambia il prefisso di una categoria che non ha ancora assegnato codici
- **THEN** il nuovo prefisso è salvato

#### Scenario: Prefisso già usato
- **WHEN** si cambia il prefisso di una categoria che ha assegnato almeno un codice, anche a un articolo poi eliminato
- **THEN** il sistema risponde 409 e il prefisso non cambia

#### Scenario: Altri dati della categoria
- **WHEN** si cambia solo il nome di una categoria con il prefisso già usato
- **THEN** la modifica è salvata e i codici non cambiano

### Requirement: Dati precedenti alla numerazione automatica
All'introduzione della numerazione i codici degli articoli esistenti MUST NOT cambiare. Le categorie esistenti SHALL ricevere un
prefisso valido e unico ricavato dal nome, modificabile finché non viene usato.

#### Scenario: Articolo esistente
- **WHEN** l'aggiornamento è applicato a un'azienda con l'articolo "BAT-LI-100"
- **THEN** il codice resta "BAT-LI-100"

#### Scenario: Categorie dal nome simile
- **WHEN** esistono "Impianto elettrico" e "Impianto idraulico"
- **THEN** ricevono due prefissi diversi, per esempio `IMPIAN` e `IMPIAA`
