## 1. Backend — modello

- [ ] 1.1 Colonne CostoOrario, CostoInternoOrario su `Dipendente`
- [ ] 1.2 Entità `TipoAttivita`, `Attrezzatura` (enum `TipoCosto`), `Mezzo`
- [ ] 1.3 Colonne di calcolo su `Azienda`
- [ ] 1.4 Migration `Anagrafiche` (AziendaId, indici per azienda)
- [ ] 1.5 `IDatiInizialiAzienda`: attività e attrezzature di esempio per ogni nuova azienda

## 2. Backend — endpoint

- [ ] 2.1 CRUD admin dipendenti con validatori (email unica, costo se RegistraOre, ultimo admin)
- [ ] 2.2 Invalidazione della cache del dipendente corrente su modifica/disattivazione; azzeramento UtenteId al cambio email; collegamento immediato se l'utente esiste
- [ ] 2.3 CRUD admin tipi di attività con riordino
- [ ] 2.4 CRUD admin attrezzature (unità 'h' forzata per Orario)
- [ ] 2.5 CRUD admin mezzi
- [ ] 2.6 GET/PUT impostazioni
- [ ] 2.7 `GET /api/v1/aziende/{aziendaId}/cataloghi` con DTO senza prezzi ed ETag
- [ ] 2.8 Interfaccia `IVerificaUtilizzo` per la cancellazione/disattivazione (implementazione vuota)

## 3. Frontend

- [ ] 3.1 Scheda Anagrafiche con segmenti e liste
- [ ] 3.2 Modale dipendente (ruolo, RegistraOre, tariffe)
- [ ] 3.3 Modali attività, attrezzatura (campi dipendenti dal tipo di costo), mezzo
- [ ] 3.4 Riordino con `ion-reorder`
- [ ] 3.5 Pagina Impostazioni (parametri di calcolo)
- [ ] 3.6 `CataloghiService` con cache e ETag

## 4. Test

- [ ] 4.1 Validazioni dipendente: costo obbligatorio, email duplicata 409, ultimo admin 409
- [ ] 4.2 Cambio email azzera UtenteId; stessa email in due aziende ammessa
- [ ] 4.3 Attrezzatura Unitaria senza unità → 400; arrotondamento non ammesso → 400
- [ ] 4.4 `/cataloghi` per Operatore non contiene alcun campo di prezzo (test sul JSON)
- [ ] 4.5 Operatore su tutti gli endpoint `/admin/*` di questa change → 403
- [ ] 4.6 Nuova azienda da piattaforma riceve i dati iniziali
- [ ] 4.8 Isolamento: anagrafiche di un'altra azienda → 404 (helper "due aziende")
- [ ] 4.7 e2e: creare un'attrezzatura unitaria e vederla nel catalogo
