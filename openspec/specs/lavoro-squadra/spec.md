# lavoro-squadra Specification

## Purpose
Lavoro di squadra: chi registra un intervento indica i colleghi presenti, che ricevono una proposta di intervento da confermare, modificare o ignorare; ognuno resta l'unico autore dei propri interventi.

## Requirements

### Requirement: Indicazione dei colleghi presenti
Nel modulo di intervento il dipendente MAY indicare i colleghi presenti tra i
dipendenti attivi con RegistraOre; al salvataggio il sistema SHALL creare una
proposta di intervento per ciascuno.

#### Scenario: Squadra di tre
- **WHEN** Luca salva l'intervento da Giulia Verdi indicando Marco e Ahmed
- **THEN** il sistema crea due proposte in attesa, una per Marco e una per Ahmed
- **AND** l'intervento di Luca viene salvato normalmente

#### Scenario: Collega senza ore
- **WHEN** Luca indica un dipendente con RegistraOre = false o disattivato
- **THEN** il sistema risponde 400

#### Scenario: Collega di un'altra azienda
- **WHEN** Luca indica l'Id di un dipendente di un'altra azienda
- **THEN** il sistema risponde 400

#### Scenario: Elenco colleghi
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** riceve `colleghi[]` della sola azienda corrente con solo `id`, `nome` e `cognome`, escluso sé stesso

### Requirement: Conferma della proposta
Il destinatario SHALL vedere le proposte in attesa nella scheda Oggi della data
interessata e MUST poterle confermare, modificare prima di confermare, o ignorare.
La conferma SHALL creare un intervento del destinatario con le stesse attività e
durate, stesso indirizzo, nessun mezzo e nessuna attrezzatura.

#### Scenario: Conferma con un tocco
- **WHEN** Marco tocca "Conferma" sulla proposta di Luca
- **THEN** il sistema crea l'intervento di Marco senza mezzo, quindi senza trasferta
- **AND** la proposta passa a Confermata

#### Scenario: Conferma con modifiche
- **WHEN** Marco tocca "Modifica", riduce la durata a 2 h perché è arrivato dopo e salva
- **THEN** l'intervento di Marco ha 2 h e la proposta passa a Confermata

#### Scenario: Ignora
- **WHEN** Ahmed tocca "Ignora"
- **THEN** la proposta passa a Ignorata e non compare più

#### Scenario: Proposta di un altro destinatario
- **WHEN** un Operatore prova a confermare una proposta destinata a un collega
- **THEN** il sistema risponde 404

#### Scenario: Intervento d'origine modificato o eliminato
- **WHEN** Luca elimina l'intervento d'origine prima che Marco confermi
- **THEN** la proposta di Marco viene annullata e scompare

#### Scenario: Mese non più modificabile
- **WHEN** il mese della proposta diventa non modificabile per gli operatori
- **THEN** la proposta non è più confermabile e l'Amministratore la vede tra le anomalie del mese
