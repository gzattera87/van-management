## ADDED Requirements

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
