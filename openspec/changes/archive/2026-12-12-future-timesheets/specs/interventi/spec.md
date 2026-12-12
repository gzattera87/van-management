# Spec Delta

## MODIFIED Requirements

### Requirement: Consultazione
Il dipendente SHALL vedere i propri interventi per giorno (scheda Oggi) e per mese
(scheda Storico, con totale ore per giorno e per mese). L'Amministratore SHALL
vedere tutti gli interventi filtrando per mese, dipendente e cliente, con gli importi.
Lo Storico MUST permettere di aprire anche i mesi futuri e di toccare i giorni futuri,
che si aprono nella scheda Oggi, così da vedere e registrare le assenze pianificate.

#### Scenario: Storico del mese
- **WHEN** Luca apre lo Storico di novembre
- **THEN** vede i giorni con interventi, le ore di ciascun giorno, i clienti e il totale ore del mese

#### Scenario: Vista amministrativa
- **WHEN** l'Amministratore filtra novembre e il cliente "Giulia Verdi"
- **THEN** vede tutti gli interventi di tutti i dipendenti presso quel cliente con importi e totale

#### Scenario: Mese futuro
- **WHEN** a dicembre Luca, nello Storico, tocca "mese successivo" due volte
- **THEN** vede febbraio con i giorni delle sue assenze già registrate colorati per tipo e il totale ore del mese a 0 h

#### Scenario: Giorno futuro dallo Storico
- **WHEN** Luca tocca nello Storico un giorno della settimana prossima
- **THEN** si apre la scheda Oggi su quel giorno, dove può registrare un'assenza

## ADDED Requirements

### Requirement: Nessun intervento con data futura
Il sistema MUST rifiutare con 400 "Non puoi registrare lavori futuri" la creazione o la modifica di un
intervento con data successiva a oggi (fuso dell'azienda) e la copia di una giornata verso una data futura,
anche quando le assenze di quella data sono accettate. Il modulo di intervento MUST NOT proporre date future.

#### Scenario: Intervento su un giorno con ferie future
- **WHEN** Luca ha registrato Ferie per lunedì prossimo e prova a registrare un intervento per lunedì prossimo
- **THEN** il sistema risponde 400 con "Non puoi registrare lavori futuri"

#### Scenario: Copia verso il futuro
- **WHEN** un dipendente chiede di copiare la giornata di ieri su domani
- **THEN** il sistema risponde 400 e non crea nulla
