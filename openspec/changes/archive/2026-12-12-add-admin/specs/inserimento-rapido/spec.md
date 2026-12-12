# Spec Delta

## ADDED Requirements

### Requirement: Scelta della persona nel modulo di aggiunta
Per l'Amministratore il modulo di aggiunta dalla scheda Oggi (schede "Attività" e "Ferie o permessi", e modulo
di assenza nei giorni futuri) MUST mostrare un campo "Persona", preimpostato sulla persona del filtro della
scheda Oggi, con le stesse persone del filtro. Il salvataggio SHALL registrare per la persona scelta. Per
l'Operatore il campo MUST NOT comparire.

#### Scenario: Aggiunta con il filtro su se stesso
- **WHEN** l'Amministratore, con il filtro "Persona" su se stesso, tocca "+"
- **THEN** il campo "Persona" indica lui stesso e il salvataggio registra a suo nome come prima di questa modifica

#### Scenario: Aggiunta con il filtro su un collega
- **WHEN** l'Amministratore, con il filtro su Luca, tocca "+"
- **THEN** il campo "Persona" indica Luca e l'Amministratore può cambiarlo prima di salvare

#### Scenario: Cambio di persona nel modulo
- **WHEN** l'Amministratore, con il filtro su se stesso, tocca "+", sceglie Marco nel campo "Persona" e salva un intervento
- **THEN** l'intervento appartiene a Marco e la scheda Oggi torna sulla stessa giornata con il filtro su Marco

#### Scenario: Ferie per un collega
- **WHEN** l'Amministratore, con il filtro su Luca, tocca "+", sceglie "Ferie o permessi" e salva "Ferie, giornata intera" fino a venerdì
- **THEN** le ferie appartengono a Luca e la scheda Oggi mostra "Ferie" sulla giornata di Luca con il messaggio di conferma

#### Scenario: Assenza futura per un collega
- **WHEN** l'Amministratore, con il filtro su Luca, su lunedì prossimo tocca "+" e salva un permesso di 2 h
- **THEN** si apre direttamente il modulo di assenza con la persona Luca e il permesso appartiene a Luca

#### Scenario: Colleghi presenti con un'altra persona
- **WHEN** nel modulo "Attività" la persona scelta non è l'Amministratore stesso
- **THEN** il modulo non mostra i "colleghi presenti" e non crea proposte

#### Scenario: Persona in modifica
- **WHEN** l'Amministratore apre dalla scheda Oggi un intervento o un'assenza di Luca
- **THEN** il modulo mostra Luca come persona senza permettere di cambiarla

#### Scenario: Modulo dell'Operatore
- **WHEN** un Operatore tocca "+" nella scheda Oggi
- **THEN** il modulo non mostra il campo "Persona" e ciò che salva appartiene sempre a lui, qualunque `dipendenteId` invii il client

#### Scenario: Persona di un'altra azienda
- **WHEN** l'Amministratore dell'azienda A salva dal modulo un intervento o un'assenza con `dipendenteId` di un dipendente dell'azienda B
- **THEN** il sistema risponde 400 sul campo `dipendenteId` e non salva nulla
