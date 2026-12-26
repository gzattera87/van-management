# prospetto-ore Specification

## Purpose

Prospetto mensile delle ore lavorate e delle assenze per il consulente del lavoro, senza importi.

## Requirements

### Requirement: Prospetto mensile
L'Amministratore MUST poter consultare ed esportare in Excel, per un mese, le ore lavorate e le assenze per tipo di ogni
dipendente, giorno per giorno e con i totali.
Le ore dei collaboratori SHALL essere consultabili a parte, e MUST NOT comparire nel file né nei totali dei dipendenti.

#### Scenario: Esportazione
- **WHEN** l'Amministratore esporta marzo 2027
- **THEN** riceve `Ore_2027-03.xlsx` con una riga per dipendente e nessun importo

#### Scenario: Giornata part-time
- **WHEN** Ahmed lavora 4 ore al giorno e ha un giorno di ferie
- **THEN** il prospetto conta 4 ore di ferie

#### Scenario: Mese non chiuso
- **WHEN** si esporta un mese non chiuso
- **THEN** il file riporta la dicitura "Provvisorio"

#### Scenario: Ufficio o Operatore
- **WHEN** un utente Ufficio o un Operatore chiede il prospetto
- **THEN** il sistema risponde 403

#### Scenario: Altra azienda
- **WHEN** un utente chiede il prospetto di un'azienda di cui non è dipendente
- **THEN** il sistema risponde 404

#### Scenario: Collaboratore nel mese
- **WHEN** Paolo, collaboratore, ha 40 ore a marzo e l'Amministratore apre ed esporta marzo
- **THEN** la pagina mostra Paolo tra i collaboratori, separato dai dipendenti
- **AND** il file non contiene Paolo e i suoi totali non comprendono le 40 ore
