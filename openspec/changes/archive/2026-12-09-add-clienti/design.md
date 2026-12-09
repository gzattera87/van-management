## Context

I clienti sono qualche decina, gli indirizzi poco di più. Le distanze cambiano solo
se cambia un indirizzo o la sede, quindi si calcolano al salvataggio e si
memorizzano: zero chiamate esterne durante l'inserimento degli interventi.

## Decisions

### Tabelle

#### Cliente
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | FK → Azienda, NOT NULL |
| Tipo | smallint | NOT NULL (Privato=1, Azienda=2, Condominio=3, Ente=4) |
| Nome | varchar(120) | NOT NULL (nome e cognome o ragione sociale) |
| PartitaIva | varchar(11) | NULL |
| CodiceFiscale | varchar(16) | NULL |
| CodiceSdi | varchar(7) | NULL |
| Pec | varchar(256) | NULL |
| Email | varchar(256) | NULL |
| Telefono | varchar(30) | NULL |
| Note | varchar(1000) | NULL |
| AddebitaTrasferta | boolean | NOT NULL default true |
| DaVerificare | boolean | NOT NULL default false |
| Attivo | boolean | NOT NULL default true |
| CreatoDaId / ModificatoDaId | int | FK → Dipendente |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: (AziendaId, Attivo, Nome); UNIQUE (AziendaId, Id); indice GIN trigram su `unaccent(lower(Nome))` per la ricerca
(estensioni `pg_trgm` e `unaccent`, disponibili su Neon).

#### IndirizzoCliente
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int identity | PK |
| AziendaId | int | NOT NULL |
| ClienteId | int | NOT NULL; FK composita (AziendaId, ClienteId) → Cliente(AziendaId, Id) |
| Etichetta | varchar(60) | NULL (es. "Villa", "Condominio Le Rose") |
| Via | varchar(150) | NOT NULL (via e civico) |
| Cap | varchar(5) | NOT NULL |
| Comune | varchar(80) | NOT NULL |
| Provincia | varchar(2) | NOT NULL |
| Latitudine | numeric(9,6) | NULL |
| Longitudine | numeric(9,6) | NULL |
| DistanzaKm | numeric(8,1) | NULL (sola andata) |
| StatoDistanza | smallint | NOT NULL (DaCalcolare=1, Calcolata=2, Manuale=3, NonTrovato=4) |
| DistanzaCalcolataIl | timestamptz | NULL |
| NoteAccesso | varchar(500) | NULL |
| Predefinito | boolean | NOT NULL default false |
| Attivo | boolean | NOT NULL default true |
| CreatoIl / ModificatoIl | timestamptz | NOT NULL |

Indici: (ClienteId); UNIQUE (ClienteId) WHERE Predefinito AND Attivo;
UNIQUE (AziendaId, ClienteId, Id) per la FK composita degli interventi
(un intervento non può puntare a un indirizzo di un altro cliente né di un'altra azienda).
AziendaId è ridondante rispetto al cliente ma serve al filtro globale e alla FK composita.

#### Azienda (colonne aggiunte)
SedeVia, SedeCap, SedeComune, SedeProvincia (varchar), SedeLatitudine,
SedeLongitudine (numeric(9,6) NULL), SedeModificataIl (timestamptz NULL).
Ogni azienda ha la propria sede: le distanze sono sempre relative alla sede
dell'azienda a cui appartiene l'indirizzo.

### Servizio geografico
```csharp
public interface IServizioGeografico
{
    Task<Coordinate?> GeocodificaAsync(IndirizzoPostale indirizzo, CancellationToken ct);
    Task<decimal?> DistanzaStradaleKmAsync(Coordinate da, Coordinate a, CancellationToken ct);
}
```
Implementazione `GoogleMapsServizioGeografico`:
- Geocoding API `GET https://maps.googleapis.com/maps/api/geocode/json?address=…&region=it&language=it`;
  si accetta il risultato solo se `location_type` è ROOFTOP, RANGE_INTERPOLATED o
  GEOMETRIC_CENTER, altrimenti NonTrovato.
- Routes API `POST https://routes.googleapis.com/directions/v2:computeRoutes` con
  `travelMode: DRIVE`, `routingPreference: TRAFFIC_UNAWARE` (SKU Essentials),
  field mask `routes.distanceMeters`; km = metri / 1000 arrotondati a 1 decimale.
- Timeout 5 s, nessun retry immediato (si ritenta al ricalcolo).

Costi: ogni SKU Essentials ha una soglia gratuita mensile (10.000 richieste alla
stesura di queste specifiche: verificare la pagina prezzi). Con qualche centinaio
di indirizzi l'uso resta molto sotto. La chiave e la soglia sono della
piattaforma, condivise tra tutte le aziende: con più aziende monitorare l'uso in
console (metrica per API) e, se serve, aggiungere un limite giornaliero per azienda. Protezioni: chiave API ristretta a Geocoding
e Routes, quota giornaliera per API impostata in console (es. 300/giorno), budget
alert già presente. Implementazione alternativa senza fatturazione Google:
`OpenRouteServiceServizioGeografico` (geocode + directions, piano Standard gratuito
con limiti giornalieri), selezionabile da configurazione `Geo:Provider`.

In sviluppo e nei test si usa `FakeServizioGeografico` (distanze deterministiche).

### Ricalcolo a blocchi
Cloud Run scala a zero e non è adatto a job in background lunghi. Il ricalcolo
massivo è guidato dal client:
`POST /api/v1/aziende/{aziendaId}/admin/distanze/ricalcola?blocco=20` elabora fino a 20 indirizzi con
dell'azienda corrente con StatoDistanza ≠ Manuale e (DistanzaCalcolataIl < SedeModificataIl o DaCalcolare),
e risponde `{ elaborati, rimanenti }`; l'app ripete finché `rimanenti = 0`.

### Unione di clienti
`POST /api/v1/aziende/{aziendaId}/admin/clienti/{id}/unisci-a/{destinazioneId}` in transazione:
entrambi i clienti devono essere dell'azienda corrente (altrimenti 404);
sposta gli indirizzi, (dalla change `add-interventi`) aggiorna `ClienteId` degli
interventi dei mesi aperti; se il cliente ha interventi in mesi chiusi → 409.

### Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/clienti | Operatore/Admin, DTO ridotto, solo attivi, `ETag` |
| POST | /api/v1/aziende/{aziendaId}/clienti | Operatore: suggerimento `{ nome, indirizzo{…} }` → DaVerificare |
| POST | /api/v1/aziende/{aziendaId}/clienti/{id}/indirizzi | Operatore: nuovo indirizzo suggerito |
| GET | /api/v1/aziende/{aziendaId}/admin/clienti?q=&attivi=&daVerificare= | elenco completo |
| POST | /api/v1/aziende/{aziendaId}/admin/clienti | `{ tipo, nome, …, indirizzi: [ {…} ] }` |
| GET/PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/clienti/{id} | |
| POST | /api/v1/aziende/{aziendaId}/admin/clienti/{id}/conferma | DaVerificare = false |
| POST | /api/v1/aziende/{aziendaId}/admin/clienti/{id}/unisci-a/{destinazioneId} | |
| POST | /api/v1/aziende/{aziendaId}/admin/clienti/{id}/indirizzi | |
| PUT/DELETE | /api/v1/aziende/{aziendaId}/admin/indirizzi/{id} | |
| PUT | /api/v1/aziende/{aziendaId}/admin/indirizzi/{id}/distanza | `{ distanzaKm }` → Manuale; `{ distanzaKm: null }` → torna automatico |
| POST | /api/v1/aziende/{aziendaId}/admin/indirizzi/{id}/ricalcola | |
| POST | /api/v1/aziende/{aziendaId}/admin/distanze/ricalcola?blocco= | `{ elaborati, rimanenti }` |
| PUT | /api/v1/aziende/{aziendaId}/admin/impostazioni/sede | geocodifica la sede |

Indirizzo nel DTO operatore:
```json
{ "id": 41, "etichetta": "Casa al mare", "indirizzoCompleto": "Via Lungomare 3, 16039 Sestri Levante (GE)",
  "latitudine": 44.27, "longitudine": 9.39, "noteAccesso": "Chiavi dal vicino", "predefinito": false }
```

### Frontend
- Admin: elenco clienti con ricerca e filtro "Da verificare"; dettaglio con
  indirizzi, badge stato distanza, km, pulsanti "Ricalcola" e "Distanza manuale";
  link "Apri in Maps" (URL `https://www.google.com/maps/search/?api=1&query=lat,lng`,
  gratuito, nessuna API).
- Impostazioni: sezione Sede con ricalcolo guidato e barra di avanzamento.
- `ClientiService` per l'operatore con cache locale (serve anche al GPS e all'offline).

## Risks / Trade-offs

- La distanza è dalla sede: se un operatore parte da casa propria non cambia
  l'addebito al cliente (scelta voluta: il cliente paga sempre lo stesso).
- Geocodifica approssimata in zone rurali → stato NonTrovato e distanza manuale.
