## 1. Infrastruttura

- [x] 1.1 Abilitare Geocoding API e Routes API sul progetto GCP; chiave API ristretta alle due API
- [x] 1.2 Quote giornaliere per API in console; segreto `Google__MapsApiKey` in Secret Manager e su Cloud Run
- [x] 1.3 (Facoltativo) chiave openrouteservice per il provider alternativo

## 2. Backend — modello

- [x] 2.1 Entità `Cliente` (enum `TipoCliente`), `IndirizzoCliente` (enum `StatoDistanza`)
- [x] 2.2 Colonne sede su `Azienda`
- [x] 2.3 Migration `Clienti` (AziendaId, FK composita indirizzo → cliente) con estensioni `pg_trgm`, `unaccent`, indici parziali e UNIQUE (ClienteId, Id)

## 3. Backend — servizio geografico

- [x] 3.1 Interfaccia `IServizioGeografico` e `FakeServizioGeografico`
- [x] 3.2 `GoogleMapsServizioGeografico` (Geocoding + computeRoutes con field mask)
- [x] 3.3 `OpenRouteServiceServizioGeografico` e selezione da `Geo:Provider`
- [x] 3.4 `CalcoloDistanzaService`: geocodifica + distanza al salvataggio solo se l'indirizzo cambia

## 4. Backend — endpoint

- [x] 4.1 CRUD admin clienti con indirizzi e validatore P.IVA / codice fiscale
- [x] 4.2 Regole indirizzo predefinito e ultimo indirizzo attivo
- [x] 4.3 Distanza manuale, ricalcolo singolo, ricalcolo a blocchi
- [x] 4.4 Sede: salvataggio e geocodifica, `SedeModificataIl`
- [x] 4.5 Endpoint operatore: elenco ridotto, suggerimento cliente e indirizzo
- [x] 4.6 Conferma e unione clienti

## 5. Frontend

- [x] 5.1 Elenco clienti admin con ricerca e filtro "Da verificare"
- [x] 5.2 Dettaglio cliente con indirizzi, stato distanza, distanza manuale, "Apri in Maps"
- [x] 5.3 Sezione Sede in Impostazioni con ricalcolo guidato a blocchi
- [x] 5.4 `ClientiService` operatore con cache locale ed ETag

## 6. Test

- [x] 6.1 Salvataggio indirizzo → Calcolata; non trovato → NonTrovato; timeout → DaCalcolare (fake)
- [x] 6.2 Modifica delle sole note non chiama il servizio (contatore chiamate del fake)
- [x] 6.3 Ricalcolo a blocchi salta le distanze manuali e termina con rimanenti = 0
- [x] 6.4 Un solo predefinito; ultimo indirizzo attivo → 409
- [x] 6.5 DTO operatore senza dati fiscali né distanze; Operatore su `/admin/clienti` → 403
- [x] 6.6 Suggerimento operatore → DaVerificare; unione sposta gli indirizzi
- [x] 6.7 Ricerca senza accenti/maiuscole
- [x] 6.8 Isolamento: clienti e indirizzi di un'altra azienda → 404; cambio sede ricalcola solo la propria azienda
