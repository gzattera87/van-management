# Spec Delta

## MODIFIED Requirements

### Requirement: Modello Excel per anagrafica
L'Amministratore MUST poter scaricare un modello `.xlsx` per ciascuna anagrafica: clienti,
dipendenti, tipi di attività, unità di misura, attrezzature e mezzi. Il modello SHALL avere un
foglio dati con le intestazioni delle colonne dell'anagrafica, menu a tendina per i valori a
scelta fissa e un foglio di istruzioni con formati, campi obbligatori e limiti.

#### Scenario: Scarico del modello dei mezzi
- **WHEN** l'Amministratore apre "Importa da Excel" dal segmento Mezzi e tocca "Scarica il modello"
- **THEN** riceve `modello-mezzi.xlsx` con le colonne Nome, Targa, Costo al km e il foglio Istruzioni

#### Scenario: Colonne del modello clienti
- **WHEN** l'Amministratore scarica il modello dei clienti
- **THEN** il foglio ha le colonne Nome, Tipo, Partita IVA, Codice fiscale, Codice SDI, PEC,
  Email, Telefono, Addebita trasferta, Note, Etichetta indirizzo, Via, CAP, Comune, Provincia,
  Note accesso

#### Scenario: Menu a tendina
- **WHEN** l'Amministratore scarica i modelli di clienti, dipendenti e attrezzature
- **THEN** Tipo propone Privato, Azienda, Condominio, Ente; Ruolo propone Amministratore e
  Operatore; Tipo costo propone Orario e Unitario; Addebita trasferta e Registra ore propongono Sì e No

#### Scenario: Modello delle unità di misura
- **WHEN** l'Amministratore apre "Importa da Excel" dal segmento Unità e scarica il modello
- **THEN** riceve `modello-unita-misura.xlsx` con le colonne Sigla, Descrizione e il foglio Istruzioni

#### Scenario: Anagrafica sconosciuta
- **WHEN** viene richiesto il modello di un'anagrafica non prevista (es. `importazioni/interventi/modello`)
- **THEN** il sistema risponde 404

### Requirement: Elementi già presenti
Una riga che corrisponde a un elemento esistente dell'azienda SHALL essere Già presente: non
viene importata né aggiorna l'esistente. Corrispondenza: tipi di attività e attrezzature per
nome tra gli attivi; unità di misura per sigla tra le attive; mezzi per targa o, senza targa,
per nome tra gli attivi; dipendenti per email (anche disattivati); clienti per partita IVA,
codice fiscale o nome (anche disattivati).

#### Scenario: Attrezzatura esistente
- **WHEN** il file contiene "Decespugliatore" e l'azienda ha già l'attrezzatura attiva "decespugliatore "
- **THEN** la riga è Già presente e l'attrezzatura esistente non cambia costo

#### Scenario: Unità di misura esistente
- **WHEN** il modello delle unità contiene "Sacco" e l'azienda ha già l'unità attiva "sacco"
- **THEN** la riga è Già presente e l'unità esistente non cambia descrizione

#### Scenario: Dipendente disattivato con la stessa email
- **WHEN** il file contiene l'email di un dipendente disattivato
- **THEN** la riga è Già presente e il dipendente resta disattivato

#### Scenario: Cliente riconosciuto dalla partita IVA
- **WHEN** il file contiene "Verdi S.r.l." con la partita IVA di un cliente esistente chiamato "Verdi srl"
- **THEN** l'elemento è Già presente e il cliente esistente non riceve nuovi indirizzi

#### Scenario: Ripetizione nello stesso file
- **WHEN** due righe del modello mezzi hanno la stessa targa
- **THEN** la seconda è in Errore con il motivo "Ripetuto alla riga N"

## ADDED Requirements

### Requirement: Unità di misura delle attrezzature importate
Nel modello attrezzature la colonna Unità di misura SHALL proporre a tendina le sigle delle
unità attive dell'azienda, escluse le ore. Per un costo Unitario la sigla MUST corrispondere,
senza distinzione di maiuscole e spazi ai bordi, a un'unità attiva diversa da "h"; altrimenti
la riga è in Errore. Le unità non vengono create dall'import delle attrezzature.

#### Scenario: Tendina delle unità
- **WHEN** l'azienda ha le unità attive h, pz, sacco e l'Amministratore scarica il modello attrezzature
- **THEN** la colonna Unità di misura propone pz e sacco

#### Scenario: Sigla riconosciuta
- **WHEN** una riga Unitaria ha Unità di misura " SACCO" e l'azienda ha l'unità attiva "sacco"
- **THEN** la riga è Valida e la conferma crea l'attrezzatura con l'unità "sacco"

#### Scenario: Unità sconosciuta
- **WHEN** una riga Unitaria ha Unità di misura "bancale" e l'azienda non ha un'unità attiva "bancale"
- **THEN** la riga è in Errore con il motivo "Unità di misura sconosciuta: bancale"
- **AND** la conferma non crea l'unità "bancale"

#### Scenario: Unità di un'altra azienda
- **WHEN** una riga Unitaria indica "bancale", che esiste solo come unità dell'azienda B, e si importa in A
- **THEN** la riga è in Errore con il motivo "Unità di misura sconosciuta: bancale"

#### Scenario: Unità disattivata nel frattempo
- **WHEN** dopo l'anteprima l'unità "sacco" viene disattivata e l'Amministratore conferma una riga che la usa
- **THEN** il sistema risponde 400 indicando la riga e non registra nulla
