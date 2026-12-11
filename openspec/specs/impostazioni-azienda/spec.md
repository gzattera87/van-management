# impostazioni-azienda Specification

## Purpose
Impostazioni dell'azienda modificabili dall'amministratore, a partire dall'indirizzo della sede usato per le distanze.

## Requirements

### Requirement: Indirizzo della sede nelle impostazioni
Le impostazioni dell'azienda SHALL includere l'indirizzo della sede (via e civico,
CAP, comune, provincia) con le coordinate ricavate dal servizio geografico.

#### Scenario: Prima configurazione
- **WHEN** l'Amministratore salva l'indirizzo della sede per la prima volta
- **THEN** le impostazioni mostrano l'indirizzo con l'indicazione "Posizione trovata" e un'anteprima sulla mappa

#### Scenario: Sede non trovata
- **WHEN** il servizio geografico non trova l'indirizzo della sede
- **THEN** il sistema salva l'indirizzo senza coordinate e mostra "Posizione non trovata"

### Requirement: Parametri di calcolo
L'Amministratore MUST poter impostare per la propria azienda: ragione sociale, partita IVA, costo al km predefinito,
aliquota IVA, arrotondamento delle durate in minuti (5, 10, 15 o 30) e se
conteggiare andata e ritorno nelle trasferte.

#### Scenario: Valori predefiniti
- **WHEN** l'Amministratore apre le impostazioni di un'azienda appena creata
- **THEN** trova CostoKmPredefinito 0,40, AliquotaIva 22, ArrotondamentoMinuti 15, ContaAndataRitorno true

#### Scenario: Arrotondamento non ammesso
- **WHEN** l'Amministratore imposta ArrotondamentoMinuti a 7
- **THEN** il sistema risponde 400

#### Scenario: Impostazioni indipendenti per azienda
- **WHEN** l'azienda A imposta AliquotaIva 10
- **THEN** le impostazioni dell'azienda B restano invariate

#### Scenario: Operatore che legge le impostazioni
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/admin/impostazioni`
- **THEN** il sistema risponde 403

### Requirement: Arrotondamento visibile agli operatori
Il sistema SHALL esporre agli Operatori solo l'arrotondamento delle durate, che
serve all'app per proporre le durate.

#### Scenario: Catalogo con passo delle durate
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** la risposta contiene `passoMinuti` e nessun altro parametro economico

### Requirement: Caricamento del logo dell'azienda
L'Amministratore MUST poter caricare dalle impostazioni il logo della propria azienda. Il sistema SHALL accettare
solo immagini PNG, JPEG o WebP di al massimo 512 KB, riconosciute dal contenuto del file e non dal nome. Un nuovo
caricamento SHALL sostituire il logo precedente e cambiarne la versione.

#### Scenario: Primo caricamento
- **WHEN** l'Amministratore carica un PNG di 40 KB
- **THEN** il sistema salva il logo, risponde con la nuova versione e le impostazioni mostrano l'anteprima del logo

#### Scenario: Sostituzione del logo
- **GIVEN** l'azienda ha già un logo
- **WHEN** l'Amministratore carica un JPEG diverso
- **THEN** il logo precedente è sostituito e la versione del logo cambia

#### Scenario: Formato non ammesso
- **WHEN** l'Amministratore carica un file SVG, un PDF o un file di testo rinominato in `.png`
- **THEN** il sistema risponde 400 con il messaggio "Formati ammessi: PNG, JPEG, WebP" e il logo resta invariato

#### Scenario: File troppo grande
- **WHEN** l'Amministratore carica un'immagine di 600 KB
- **THEN** il sistema risponde 400 con il messaggio "Il logo può pesare al massimo 512 KB"

#### Scenario: Logo indipendente per azienda
- **WHEN** l'Amministratore dell'azienda A carica un logo
- **THEN** l'azienda B mantiene il proprio logo, o nessun logo se non l'aveva

#### Scenario: Operatore che carica il logo
- **WHEN** un Operatore chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni/logo`
- **THEN** il sistema risponde 403

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni/logo`
- **THEN** il sistema risponde 404

### Requirement: Rimozione del logo dell'azienda
L'Amministratore MUST poter rimuovere il logo dell'azienda; dopo la rimozione l'app SHALL tornare a mostrare il
logo dell'app.

#### Scenario: Rimozione
- **GIVEN** l'azienda ha un logo
- **WHEN** l'Amministratore sceglie "Rimuovi logo" e conferma
- **THEN** il sistema risponde 204, la versione del logo diventa null e l'intestazione mostra il logo dell'app

#### Scenario: Rimozione senza logo
- **WHEN** l'Amministratore rimuove il logo di un'azienda che non lo ha
- **THEN** il sistema risponde 204 e nulla cambia

#### Scenario: Operatore che rimuove il logo
- **WHEN** un Operatore chiama `DELETE /api/v1/aziende/{aziendaId}/admin/impostazioni/logo`
- **THEN** il sistema risponde 403 e il logo resta invariato

### Requirement: Lettura del logo dell'azienda
Ogni Dipendente attivo dell'azienda, Operatore compreso, MUST poter scaricare il logo della propria azienda.
Chi non è Dipendente attivo di quell'azienda MUST NOT riceverlo.

#### Scenario: Operatore che legge il logo
- **GIVEN** l'azienda ha un logo PNG
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/logo`
- **THEN** il sistema risponde 200 con l'immagine, `Content-Type: image/png` e un ETag pari alla versione del logo

#### Scenario: Logo non cambiato
- **WHEN** l'app richiede il logo con `If-None-Match` uguale alla versione corrente
- **THEN** il sistema risponde 304 senza corpo

#### Scenario: Azienda senza logo
- **WHEN** un Dipendente chiama `GET /api/v1/aziende/{aziendaId}/logo` per un'azienda senza logo
- **THEN** il sistema risponde 404

#### Scenario: Logo di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda B chiama `GET /api/v1/aziende/{B}/logo`
- **THEN** il sistema risponde 404 anche se l'azienda B ha un logo

### Requirement: Versione del logo nel profilo
La risposta di `GET /api/v1/me` SHALL indicare per ogni azienda dell'utente la versione del logo (`logoVersione`),
null se l'azienda non ha un logo, senza includere l'immagine.

#### Scenario: Profilo con e senza logo
- **GIVEN** l'utente è Dipendente dell'azienda A, con logo, e dell'azienda B, senza logo
- **WHEN** chiama `GET /api/v1/me`
- **THEN** l'azienda A ha `logoVersione` valorizzata e l'azienda B ha `logoVersione` null

### Requirement: Modalità di chiusura delle voci della lista lavori
L'Amministratore MUST poter scegliere per la propria azienda come gli interventi registrati chiudono le
voci della lista lavori: Totale (basta un'ora registrata) o Parziale (la voce si chiude quando le ore
registrate raggiungono la stima). La modalità predefinita SHALL essere Totale, anche per le aziende già
esistenti.

#### Scenario: Valore predefinito
- **WHEN** l'Amministratore apre le impostazioni di un'azienda appena creata o già esistente prima di questa funzione
- **THEN** trova la modalità di chiusura Totale

#### Scenario: Passaggio a Parziale
- **WHEN** l'Amministratore sceglie la modalità Parziale e salva
- **THEN** le impostazioni mostrano Parziale e la lista lavori applica la nuova regola

#### Scenario: Impostazioni salvate da un client che non conosce il campo
- **WHEN** l'app salva le impostazioni senza indicare la modalità di chiusura
- **THEN** la modalità resta quella salvata

#### Scenario: Valore non ammesso
- **WHEN** l'Amministratore invia una modalità diversa da Totale o Parziale
- **THEN** il sistema risponde 400

#### Scenario: Modalità indipendente per azienda
- **WHEN** l'azienda A passa alla modalità Parziale
- **THEN** l'azienda B resta nella propria modalità

#### Scenario: Operatore che cambia la modalità
- **WHEN** un Operatore chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni`
- **THEN** il sistema risponde 403 e la modalità non cambia

#### Scenario: Utente di un'altra azienda
- **WHEN** un utente che non è Dipendente attivo dell'azienda chiama `PUT /api/v1/aziende/{aziendaId}/admin/impostazioni`
- **THEN** il sistema risponde 404

#### Scenario: Catalogo dell'Operatore
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** la risposta non contiene la modalità di chiusura
