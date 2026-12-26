# collaboratori Specification

## Purpose

Professionisti a partita IVA che lavorano in officina senza essere assunti: collegamento al fornitore, compenso a ore o a corpo e confronto con le fatture ricevute.

## Requirements

### Requirement: Anagrafica dei collaboratori
L'Amministratore MUST poter indicare per ogni persona se è Dipendente o Collaboratore. Un Collaboratore MUST essere collegato a un fornitore della stessa azienda
e avere il ruolo Operatore. Senza indicazione una persona nuova SHALL essere Dipendente.

#### Scenario: Nuovo collaboratore
- **WHEN** l'Amministratore crea "Paolo Neri" come Collaboratore collegato al fornitore "Neri Impianti"
- **THEN** Paolo compare nell'elenco come Collaboratore, con il nome del fornitore

#### Scenario: Fornitore mancante
- **WHEN** si salva un Collaboratore senza fornitore
- **THEN** il sistema risponde 400 sul campo `soggettoId`

#### Scenario: Soggetto non valido
- **WHEN** si collega un soggetto che non è fornitore, è disattivato o è di un'altra azienda
- **THEN** il sistema risponde 400 sul campo `soggettoId`

#### Scenario: Ruolo non ammesso
- **WHEN** si salva un Collaboratore con ruolo Ufficio o Amministratore
- **THEN** il sistema risponde 400 sul campo `ruolo`

#### Scenario: Due persone dello stesso fornitore
- **WHEN** si collega al fornitore "Neri Impianti" anche "Sara Neri"
- **THEN** entrambe le persone sono salvate

#### Scenario: Filtro dell'elenco
- **WHEN** l'Amministratore filtra l'elenco per Collaboratore
- **THEN** vede solo i collaboratori

#### Scenario: Collaboratore di un'altra azienda
- **WHEN** l'Amministratore di A apre un collaboratore dell'azienda B
- **THEN** il sistema risponde 404

#### Scenario: Ufficio o Operatore
- **WHEN** un utente Ufficio o un Operatore crea o modifica un collaboratore
- **THEN** il sistema risponde 403

### Requirement: Lavoro in officina
Un Collaboratore SHALL poter essere invitato, pianificato e registrare le proprie ore come un Dipendente con ruolo Operatore.

#### Scenario: Ore del collaboratore
- **WHEN** Paolo registra 3 ore sulla commessa 7/2027
- **THEN** la registrazione è salvata a suo nome e conta tra le ore della commessa

#### Scenario: Lavoro assegnato
- **WHEN** l'Ufficio assegna a Paolo una fase per giovedì
- **THEN** il lavoro compare nella griglia, dove Paolo è riconoscibile come collaboratore, e nella sua agenda

#### Scenario: Importi nascosti
- **WHEN** Paolo chiama un qualsiasi endpoint a lui permesso
- **THEN** la risposta non contiene la sua tariffa, compensi a corpo né altri importi

### Requirement: Cambio di rapporto
L'Amministratore MUST poter correggere il rapporto di una persona finché la correzione non altera compensi, mesi chiusi o accordi già registrati.

#### Scenario: Correzione
- **WHEN** Paolo, inserito come Dipendente e con ore solo in mesi aperti, diventa Collaboratore
- **THEN** la modifica è salvata e le sue ore restano

#### Scenario: Dati già consolidati
- **WHEN** la persona ha compensi mensili, oppure ore o assenze in un mese chiuso
- **THEN** il sistema risponde 409 spiegando il motivo

#### Scenario: Assenze da dipendente
- **WHEN** diventa Collaboratore una persona con ferie, permessi, malattia o infortunio registrati
- **THEN** il sistema risponde 409 e chiede di sistemare prima quelle assenze

#### Scenario: Compensi a corpo presenti
- **WHEN** diventa Dipendente un Collaboratore con compensi a corpo su una commessa
- **THEN** il sistema risponde 409

### Requirement: Compenso a ore
Le ore di un Collaboratore SHALL costare la tariffa in vigore quel giorno, registrata con decorrenza dall'Amministratore e visibile solo a lui.

#### Scenario: Costo sulla commessa
- **GIVEN** Paolo a 28,00 €/h
- **WHEN** registra 600 minuti su una commessa
- **THEN** la manodopera reale della commessa aumenta di 280,00 €

#### Scenario: Ufficio
- **WHEN** un utente Ufficio chiede la tariffa di Paolo
- **THEN** il sistema risponde 403

### Requirement: Compenso a corpo
Se su una commessa c'è un compenso a corpo per un Collaboratore, tutte le sue ore su quella commessa SHALL avere costo zero, a costi reali e a costi standard,
e il costo SHALL essere l'importo pattuito.

#### Scenario: Nessun doppio conteggio
- **GIVEN** Paolo a 28,00 €/h con 600 minuti su una commessa
- **WHEN** l'Ufficio registra per lui un compenso a corpo di 600,00 €
- **THEN** il consuntivo conta 600,00 € tra gli altri costi e 0,00 € per le sue ore
- **AND** i 600 minuti restano tra le ore effettive

#### Scenario: Altre commesse
- **WHEN** Paolo registra ore su una commessa senza un suo compenso a corpo
- **THEN** quelle ore costano la sua tariffa

#### Scenario: Compenso eliminato
- **WHEN** si elimina il compenso a corpo
- **THEN** le ore di Paolo su quella commessa tornano a costare la tariffa

### Requirement: Riepilogo dei collaboratori
L'Amministratore SHALL vedere, per un intervallo di mesi e per ogni fornitore collegato, compenso a ore, costi a corpo o esterni, imponibile delle fatture ricevute
e differenza. Le note di credito SHALL ridurre il fatturato.

#### Scenario: Ancora da fatturare
- **GIVEN** 280,00 € di ore, 600,00 € a corpo e una fattura da 500,00 € di imponibile
- **WHEN** l'Amministratore apre il riepilogo del periodo
- **THEN** il maturato è 880,00 € e restano da fatturare 380,00 €

#### Scenario: Tariffa mancante
- **WHEN** ci sono ore non a corpo in giorni senza tariffa in vigore
- **THEN** il maturato è indicato come parziale, con le ore senza tariffa

#### Scenario: Due persone, un fornitore
- **WHEN** Paolo e Sara sono collegati allo stesso fornitore
- **THEN** il riepilogo ha una riga per il fornitore, con le ore di ciascuno

#### Scenario: Intervallo non valido
- **WHEN** l'intervallo supera 12 mesi o finisce prima di iniziare
- **THEN** il sistema risponde 400

#### Scenario: Ufficio o Operatore
- **WHEN** un utente Ufficio o un Operatore chiede il riepilogo
- **THEN** il sistema risponde 403 e non riceve importi

#### Scenario: Altra azienda
- **WHEN** un utente chiede il riepilogo di un'azienda di cui non fa parte
- **THEN** il sistema risponde 404
