# periodi Specification

## Purpose
Stati del mese di un'azienda (Aperto, InVerifica, Chiuso) e modifiche consentite a ciascun ruolo in base allo stato.

## Requirements

### Requirement: Stati del mese
Per ogni azienda, ogni mese MUST trovarsi in uno degli stati Aperto, InVerifica, Chiuso; un mese senza
record è Aperto. Le transizioni ammesse SHALL essere: Aperto → InVerifica,
InVerifica → Aperto, InVerifica → Chiuso, Chiuso → InVerifica (riapertura).

#### Scenario: Avvio della verifica
- **WHEN** l'Amministratore sceglie "Avvia verifica" su novembre aperto
- **THEN** novembre passa a InVerifica e la transizione viene registrata con data e autore

#### Scenario: Transizione non ammessa
- **WHEN** l'Amministratore chiede di chiudere un mese Aperto
- **THEN** il sistema risponde 409 con "Avvia prima la verifica"

#### Scenario: Riapertura con motivo
- **WHEN** l'Amministratore riapre novembre chiuso indicando il motivo "Ore di Marco mancanti"
- **THEN** novembre torna InVerifica e il registro conserva il motivo

#### Scenario: Riapertura senza motivo
- **WHEN** l'Amministratore riapre un mese senza motivo
- **THEN** il sistema risponde 400

#### Scenario: Aziende indipendenti
- **WHEN** l'azienda A chiude novembre
- **THEN** novembre dell'azienda B resta nel suo stato e i suoi interventi restano modificabili

#### Scenario: Operatore sugli stati
- **WHEN** un Operatore chiama un endpoint `/api/v1/aziende/{aziendaId}/admin/periodi/*`
- **THEN** il sistema risponde 403

### Requirement: Modifiche consentite per stato
Gli interventi SHALL essere modificabili da tutti in un mese
Aperto, solo dall'Amministratore in un mese InVerifica, da nessuno in un mese Chiuso.

#### Scenario: Operatore in un mese in verifica
- **WHEN** un Operatore crea, modifica o elimina un intervento di un mese InVerifica
- **THEN** il sistema risponde 409 con "Il mese è in verifica: chiedi all'amministratore"

#### Scenario: Amministratore in un mese in verifica
- **WHEN** l'Amministratore corregge un intervento di un mese InVerifica
- **THEN** il sistema salva e ricalcola l'intervento

#### Scenario: Amministratore in un mese chiuso
- **WHEN** l'Amministratore modifica un intervento di un mese Chiuso
- **THEN** il sistema risponde 409 con "Il mese è chiuso: riaprilo per modificarlo"

#### Scenario: Indicazione nell'app
- **WHEN** un Operatore apre la scheda Oggi su una data di un mese non modificabile
- **THEN** l'app nasconde "+" e mostra "Mese chiuso alle modifiche"
