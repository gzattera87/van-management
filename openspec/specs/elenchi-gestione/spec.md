# elenchi-gestione Specification

## Purpose
Comportamento comune degli elenchi e dei campi di scelta dell'area Gestione.

## Requirements

### Requirement: Ricerca, ordinamento e paginazione
Gli elenchi dell'area Gestione SHALL essere cercati, ordinati e paginati dal server, con 50
elementi per pagina predefiniti e al massimo 200. La ricerca SHALL ignorare maiuscole e accenti.

#### Scenario: Ricerca senza accenti
- **WHEN** l'utente cerca "unita" in un elenco che contiene "Unità pompa"
- **THEN** l'elenco mostra "Unità pompa"

#### Scenario: Ordinamento non previsto
- **WHEN** si chiede l'ordinamento per un campo non ammesso
- **THEN** il sistema risponde 400

#### Scenario: Ritorno all'elenco
- **WHEN** l'utente filtra, apre un elemento e torna indietro
- **THEN** ritrova gli stessi filtri, ordine e pagina

### Requirement: Uso da tastiera
Elenchi e campi di scelta con ricerca SHALL essere utilizzabili con la sola tastiera.

#### Scenario: Scelta di una voce
- **WHEN** l'utente scrive in un campo di scelta, scende con la freccia e preme Invio
- **THEN** la voce è scelta e il cursore passa al campo successivo

### Requirement: Adattamento allo schermo
Sotto 768 px di larghezza gli elenchi SHALL mostrare schede verticali senza scorrimento orizzontale.

#### Scenario: Smartphone
- **WHEN** l'Ufficio apre un elenco su uno schermo largo 360 px
- **THEN** vede una scheda per elemento con i campi principali

### Requirement: Dati attivi e disattivati
Gli elenchi di anagrafica SHALL mostrare solo gli elementi attivi, con un filtro per includere i
disattivati.

#### Scenario: Elementi disattivati
- **WHEN** l'utente attiva il filtro "Mostra disattivati"
- **THEN** l'elenco include i disattivati, riconoscibili, e permette di riattivarli
