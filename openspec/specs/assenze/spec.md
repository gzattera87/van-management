# assenze Specification

## Purpose
Registrazione delle assenze dei dipendenti (ferie, permessi, malattia, maltempo, infortunio, altro) a giornata intera o a ore, per le buste paga e per non segnalare come giorno senza ore chi era assente.

## Requirements

### Requirement: Registrazione delle assenze
Un dipendente con RegistraOre MUST poter registrare per sé un'assenza con data,
tipo (Ferie, Permesso, Malattia, Maltempo, Infortunio, Altro), giornata intera
oppure numero di minuti, e nota facoltativa. L'Amministratore MUST poterlo fare per
qualunque dipendente. Valgono le regole di modificabilità del mese.

#### Scenario: Giorno di maltempo
- **WHEN** Luca registra per oggi "Maltempo, giornata intera"
- **THEN** la scheda Oggi mostra "Maltempo" e nessun avviso di giornata vuota

#### Scenario: Permesso a ore e lavoro nello stesso giorno
- **WHEN** Luca registra un permesso di 2 h e interventi per 6 h nella stessa data
- **THEN** entrambi vengono salvati

#### Scenario: Giornata intera e interventi
- **WHEN** esiste un'assenza a giornata intera e il dipendente registra un intervento nella stessa data
- **THEN** il sistema salva ma restituisce l'avviso "Hai un'assenza registrata per questo giorno"

#### Scenario: Assenza altrui
- **WHEN** un Operatore legge o modifica l'assenza di un collega
- **THEN** il sistema risponde 404

#### Scenario: Dipendente di un'altra azienda
- **WHEN** l'Amministratore registra un'assenza indicando un dipendente di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Periodo di più giorni
- **WHEN** l'Amministratore registra Ferie dal 22/12 al 31/12
- **THEN** il sistema crea un'assenza a giornata intera per ogni giorno da lunedì a venerdì non festivo dell'intervallo
