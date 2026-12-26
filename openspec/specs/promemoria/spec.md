# promemoria Specification

## Purpose

Notifiche sui lavori assegnati, sulle ore non registrate e sul mese da chiudere.

## Requirements

### Requirement: Notifiche dei lavori
Il sistema SHALL notificare al dipendente assegnazione, spostamento e rimozione di un lavoro di oggi o futuro.

#### Scenario: Nuovo lavoro
- **WHEN** l'Ufficio assegna a Luca un lavoro per giovedì
- **THEN** Luca riceve una notifica che apre la sua agenda a quel giorno

#### Scenario: Servizio non raggiungibile
- **WHEN** l'invio della notifica fallisce
- **THEN** il lavoro resta salvato

### Requirement: Promemoria delle ore
Nei giorni lavorativi, all'orario impostato, il sistema SHALL ricordare di registrare le ore a chi non ha ore né assenze, al massimo una volta
al giorno. Ciascuno MUST poterlo disattivare. Un collaboratore SHALL riceverlo solo se quel giorno ha un lavoro pianificato.

#### Scenario: Ore già registrate
- **WHEN** Luca ha già registrato ore oggi
- **THEN** non riceve il promemoria

#### Scenario: Promemoria disattivato
- **WHEN** Marco ha disattivato i promemoria
- **THEN** non lo riceve

#### Scenario: Collaboratore non previsto
- **WHEN** Paolo, collaboratore, oggi non ha lavori pianificati
- **THEN** non riceve il promemoria

#### Scenario: Collaboratore previsto
- **WHEN** Paolo oggi ha un lavoro pianificato e non ha registrato ore
- **THEN** riceve il promemoria

### Requirement: Mese da chiudere
Il giorno 3 di ogni mese il sistema SHALL avvisare gli Amministratori se il mese precedente non è chiuso.

#### Scenario: Mese ancora aperto
- **WHEN** il 3 aprile marzo è Aperto
- **THEN** gli Amministratori ricevono un avviso che apre la pagina del mese

### Requirement: Esecuzione protetta
L'endpoint che esegue gli invii MUST accettare solo il servizio di pianificazione configurato.

#### Scenario: Chiamata non autorizzata
- **WHEN** un client chiama l'endpoint senza un token valido
- **THEN** il sistema risponde 401
