## MODIFIED Requirements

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
