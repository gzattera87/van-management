# mezzi Specification

## Purpose
Catalogo dei mezzi aziendali con costo al chilometro per la valorizzazione delle trasferte.

## Requirements

### Requirement: Catalogo dei mezzi
L'Amministratore MUST poter gestire i mezzi aziendali con nome, targa facoltativa,
costo al km facoltativo e attivo. Se il costo al km è vuoto vale quello
predefinito delle impostazioni.

#### Scenario: Furgone con costo proprio
- **WHEN** l'Amministratore crea "Furgone Ducato", targa "AB123CD", CostoKm 0,45
- **THEN** le trasferte con quel mezzo si valorizzano a 0,45 €/km

#### Scenario: Mezzo senza costo proprio
- **WHEN** l'Amministratore crea "Auto aziendale" senza CostoKm
- **THEN** le trasferte con quel mezzo usano il costo al km predefinito

#### Scenario: Mezzo di un'altra azienda
- **WHEN** l'Amministratore modifica `mezzi/{id}` con l'Id di un mezzo di un'altra azienda
- **THEN** il sistema risponde 404

#### Scenario: Disattivazione di un mezzo usato
- **WHEN** l'Amministratore elimina un mezzo usato in un intervento
- **THEN** il sistema lo disattiva invece di cancellarlo

#### Scenario: Operatore che legge i mezzi
- **WHEN** un Operatore chiama `GET /api/v1/aziende/{aziendaId}/cataloghi`
- **THEN** riceve i mezzi attivi con `id`, `nome`, `targa` e senza `costoKm`
