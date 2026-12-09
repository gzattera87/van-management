## 1. Backend — modello

- [x] 1.1 Colonne CostoOrario, CostoInternoOrario su `Dipendente`
- [x] 1.2 Entità `TipoAttivita`, `Attrezzatura` (enum `TipoCosto`), `Mezzo`
- [x] 1.3 Colonne di calcolo su `Azienda`
- [x] 1.4 Migration `Anagrafiche` (AziendaId, indici per azienda)
- [x] 1.5 `IDatiInizialiAzienda`: attività e attrezzature di esempio per ogni nuova azienda

## 2. Backend — endpoint

- [x] 2.1 CRUD admin dipendenti con validatori (email unica, costo se RegistraOre, ultimo admin)
- [x] 2.2 Invalidazione della cache del dipendente corrente su modifica/disattivazione; azzeramento UtenteId al cambio email; collegamento immediato se l'utente esiste
- [x] 2.3 CRUD admin tipi di attività con riordino
- [x] 2.4 CRUD admin attrezzature (unità 'h' forzata per Orario)
- [x] 2.5 CRUD admin mezzi
- [x] 2.6 GET/PUT impostazioni
- [x] 2.7 `GET /api/v1/aziende/{aziendaId}/cataloghi` con DTO senza prezzi ed ETag
- [x] 2.8 Interfaccia `IVerificaUtilizzo` per la cancellazione/disattivazione (implementazione vuota)

## 3. Frontend

- [x] 3.1 Scheda Anagrafiche con segmenti e liste
- [x] 3.2 Modale dipendente (ruolo, RegistraOre, tariffe)
- [x] 3.3 Modali attività, attrezzatura (campi dipendenti dal tipo di costo), mezzo
- [x] 3.4 Riordino con `ion-reorder`
- [x] 3.5 Pagina Impostazioni (parametri di calcolo)
- [x] 3.6 `CataloghiService` con cache e ETag

## 4. Test

- [x] 4.1 Validazioni dipendente: costo obbligatorio, email duplicata 409, ultimo admin 409
- [x] 4.2 Cambio email azzera UtenteId; stessa email in due aziende ammessa
- [x] 4.3 Attrezzatura Unitaria senza unità → 400; arrotondamento non ammesso → 400
- [x] 4.4 `/cataloghi` per Operatore non contiene alcun campo di prezzo (test sul JSON)
- [x] 4.5 Operatore su tutti gli endpoint `/admin/*` di questa change → 403
- [x] 4.6 Nuova azienda da piattaforma riceve i dati iniziali
- [x] 4.8 Isolamento: anagrafiche di un'altra azienda → 404 (helper "due aziende")
- [x] 4.7 e2e: creare un'attrezzatura unitaria e vederla nel catalogo
