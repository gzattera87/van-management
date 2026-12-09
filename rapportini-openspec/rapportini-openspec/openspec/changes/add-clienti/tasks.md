## 1. Infrastruttura

- [ ] 1.1 Abilitare Geocoding API e Routes API sul progetto GCP; chiave API ristretta alle due API
- [ ] 1.2 Quote giornaliere per API in console; segreto `Google__MapsApiKey` in Secret Manager e su Cloud Run
- [ ] 1.3 (Facoltativo) chiave openrouteservice per il provider alternativo

## 2. Backend — modello

- [ ] 2.1 Entità `Cliente` (enum `TipoCliente`), `IndirizzoCliente` (enum `StatoDistanza`)
- [ ] 2.2 Colonne sede su `Azienda`
- [ ] 2.3 Migration `Clienti` (AziendaId, FK composita indirizzo → cliente) con estensioni `pg_trgm`, `unaccent`, indici parziali e UNIQUE (ClienteId, Id)

## 3. Backend — servizio geografico

- [ ] 3.1 Interfaccia `IServizioGeografico` e `FakeServizioGeografico`
- [ ] 3.2 `GoogleMapsServizioGeografico` (Geocoding + computeRoutes con field mask)
- [ ] 3.3 `OpenRouteServiceServizioGeografico` e selezione da `Geo:Provider`
- [ ] 3.4 `CalcoloDistanzaService`: geocodifica + distanza al salvataggio solo se l'indirizzo cambia

## 4. Backend — endpoint

- [ ] 4.1 CRUD admin clienti con indirizzi e validatore P.IVA / codice fiscale
- [ ] 4.2 Regole indirizzo predefinito e ultimo indirizzo attivo
- [ ] 4.3 Distanza manuale, ricalcolo singolo, ricalcolo a blocchi
- [ ] 4.4 Sede: salvataggio e geocodifica, `SedeModificataIl`
- [ ] 4.5 Endpoint operatore: elenco ridotto, suggerimento cliente e indirizzo
- [ ] 4.6 Conferma e unione clienti

## 5. Frontend

- [ ] 5.1 Elenco clienti admin con ricerca e filtro "Da verificare"
- [ ] 5.2 Dettaglio cliente con indirizzi, stato distanza, distanza manuale, "Apri in Maps"
- [ ] 5.3 Sezione Sede in Impostazioni con ricalcolo guidato a blocchi
- [ ] 5.4 `ClientiService` operatore con cache locale ed ETag

## 6. Test

- [ ] 6.1 Salvataggio indirizzo → Calcolata; non trovato → NonTrovato; timeout → DaCalcolare (fake)
- [ ] 6.2 Modifica delle sole note non chiama il servizio (contatore chiamate del fake)
- [ ] 6.3 Ricalcolo a blocchi salta le distanze manuali e termina con rimanenti = 0
- [ ] 6.4 Un solo predefinito; ultimo indirizzo attivo → 409
- [ ] 6.5 DTO operatore senza dati fiscali né distanze; Operatore su `/admin/clienti` → 403
- [ ] 6.6 Suggerimento operatore → DaVerificare; unione sposta gli indirizzi
- [ ] 6.7 Ricerca senza accenti/maiuscole
- [ ] 6.8 Isolamento: clienti e indirizzi di un'altra azienda → 404; cambio sede ricalcola solo la propria azienda
