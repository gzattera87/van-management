# attivita-commerciali Specification

## Purpose

Diario dei contatti con clienti e potenziali e promemoria dei soggetti da ricontattare.

## Requirements

### Requirement: Diario del soggetto
Amministratore e Ufficio MUST poter registrare note datate su un soggetto, con autore.

#### Scenario: Nota dopo una telefonata
- **WHEN** l'Ufficio registra "Interessato a un letto a castello"
- **THEN** la nota compare in cima al diario con data e autore

#### Scenario: Soggetto di un'altra azienda
- **WHEN** si registra una nota su un soggetto di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Operatore
- **WHEN** un Operatore legge il diario di un soggetto
- **THEN** il sistema risponde 403

### Requirement: Prossimo contatto
Il sistema SHALL elencare i soggetti da ricontattare entro oggi, dai più in ritardo.

#### Scenario: Contatto scaduto
- **GIVEN** "Marco Riva" ha il prossimo contatto tre giorni fa
- **WHEN** l'Ufficio apre la pagina iniziale
- **THEN** lo vede in cima a "Da ricontattare" con il ritardo

#### Scenario: Contatto fatto
- **WHEN** l'Ufficio registra una nota e svuota la data
- **THEN** il soggetto esce dall'elenco
