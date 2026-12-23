# articoli Specification

## Purpose
Anagrafica unica di materiali, servizi e assiemi, con categorie, prezzi di listino, costi e importazione.

## Requirements

### Requirement: Anagrafica degli articoli
Amministratore e Ufficio MUST poter gestire articoli con codice unico, descrizione, tipo
(Materiale, Servizio, Assieme), categoria, unità di misura, prezzo di listino, costo, aliquota
IVA, peso, gestione a magazzino e scorta minima.

#### Scenario: Nuovo materiale
- **WHEN** l'Ufficio crea "BAT-LI-100", "Batteria litio 100 Ah", pz, listino 890,00, costo 610,00
- **THEN** l'articolo è attivo e mostra un margine del 31,46%

#### Scenario: Codice duplicato
- **WHEN** si crea un articolo con un codice già usato, anche da un articolo disattivato
- **THEN** il sistema risponde 409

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
Amministratore e Ufficio MUST poter creare categorie e sottocategorie, su due livelli al massimo.

#### Scenario: Terzo livello
- **WHEN** si crea una categoria sotto una sottocategoria
- **THEN** il sistema risponde 400

#### Scenario: Filtro per categoria
- **WHEN** si filtra l'elenco per "Impianto elettrico"
- **THEN** compaiono anche gli articoli delle sue sottocategorie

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
Il sistema SHALL permettere di importare articoli da Excel, riconoscendo quelli già presenti dal
codice e creando le categorie mancanti solo alla conferma.

#### Scenario: Categoria nuova
- **WHEN** il file contiene la categoria "Riscaldamento", non presente
- **THEN** l'anteprima segnala che verrà creata e la conferma la crea una sola volta

#### Scenario: Unità sconosciuta
- **WHEN** una riga usa un'unità non attiva nell'azienda
- **THEN** la riga è in Errore con il motivo "Unità di misura sconosciuta"

### Requirement: Costo aggiornato dai carichi
Per gli articoli gestiti a magazzino il costo SHALL diventare il costo medio ponderato dopo ogni carico. Distinte e preventivi
nuovi SHALL usare il valore aggiornato; i documenti esistenti MUST NOT cambiare.

#### Scenario: Carico a un prezzo più alto
- **WHEN** un carico porta il costo medio da 610,00 € a 620,00 €
- **THEN** l'articolo mostra costo 620,00 € e i preventivi già creati mantengono 610,00 €

#### Scenario: Disattivare la gestione a magazzino
- **WHEN** si toglie la gestione a magazzino a un articolo con giacenza diversa da zero
- **THEN** il sistema risponde 409
