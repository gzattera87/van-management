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
