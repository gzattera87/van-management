## Context

green-sheets è multi-azienda, con Minimal API per feature, query filter su `AziendaId` e FK
composite. Queste basi restano identiche. Cambiano dominio, ruoli e disposizione delle pagine.

## Goals / Non-Goals

**Goals**
- App vuota ma completa: accesso, ruoli, dipendenti, impostazioni, deploy, backup.
- Componenti comuni d'ufficio pronti per le change successive.

**Non-Goals**
- Aggiornamenti condivisi tra i due repository: da qui divergono.
- Migrazione di dati da green-sheets o da Odoo.

## Decisions

### D1. Copia del repository
```powershell
git clone https://github.com/gzattera87/green-sheets.git allestimenti
cd allestimenti
git tag origine-green-sheets
git remote set-url origin https://github.com/gzattera87/allestimenti.git
git push -u origin main --tags
```
Il tag rende recuperabile ogni file rimosso. Alternativa scartata: libreria condivisa, che
legherebbe i rilasci di due clienti.

### D2. Cosa resta e cosa si toglie
| Area | Azione |
|---|---|
| `Auth/`, Me, Piattaforma, Inviti, LinkApp, logo, sblocco biometrico | Resta |
| Dipendenti, Impostazioni, unità di misura, `Importazioni/` (motore) | Resta, si adatta |
| Geo, distanze, Mezzo, trasferte, Canoni, ReportClienti, FatturazioneMese | Si elimina |
| Cliente, TipoAttivita, Attrezzatura e relativi tracciati | Si toglie; torna in `add-soggetti` e `add-articoli` |
| Intervento, Proposte, Assenze, Periodi, VerificaMese, ProspettoOre, ListaLavori, LavoriPianificati, Simulazione, Promemoria, CalendarioDipendente, coda offline, Dashboard | Si toglie; torna nel Rilascio 2 |

### D3. Ruoli
`RuoloDipendente { Amministratore = 1, Operatore = 2, Ufficio = 3 }`. Nuova policy
`Gestione` (Amministratore o Ufficio) sul gruppo `/aziende/{aziendaId}/gestione`.
La policy `Amministratore` su `/admin` non cambia.

### D4. Dipendente e costo orario
Da `Dipendente` si tolgono `CostoOrario`, `CostoInternoOrario`, `PromemoriaAttivi`,
`UltimoPromemoriaIl`, `TokenCalendario` (gli ultimi tre tornano nel Rilascio 2).

`CostoDipendente`
| Colonna | Tipo | Vincoli |
|---|---|---|
| Id | int | PK |
| AziendaId | int | NOT NULL |
| DipendenteId | int | FK composita (AziendaId, DipendenteId) |
| Dal | date | NOT NULL |
| CostoOrario | numeric(12,4) | NOT NULL, CHECK > 0 |
| CreatoIl, ModificatoIl | timestamptz | NOT NULL |

UNIQUE (DipendenteId, Dal). Costo in vigore alla data D = riga con `Dal` massimo ≤ D; senza
righe il costo è assente e il consuntivo lo segnalerà come anomalia.

### D5. Azienda
Si tolgono coordinate, costo al km, andata e ritorno, modalità di chiusura lavori, orario
promemoria. Si aggiungono `CodiceFiscale varchar(16)`, `Telefono varchar(30)`,
`Email varchar(256)`, `Pec varchar(256)`, `Iban varchar(34)`, `NotePiePagina varchar(500)`:
compaiono nei PDF. `AliquotaIva` si toglie: le aliquote diventano un'anagrafica in `add-articoli`.

### D6. Endpoint
| Metodo | Path | Note |
|---|---|---|
| GET, POST | /admin/dipendenti | come green-sheets, senza tariffe |
| GET, PUT, DELETE | /admin/dipendenti/{id} | |
| GET, POST | /admin/dipendenti/{id}/costi | `{ dal, costoOrario }` |
| DELETE | /admin/dipendenti/{id}/costi/{costoId} | |
| GET, PUT | /admin/impostazioni | |
| GET, POST, PUT, DELETE | /gestione/unita-misura | prima sotto `/admin` |
| GET, POST | /gestione/importazioni/{anagrafica}/... | dipendenti resta riservato all'Amministratore |

Tutti i path sono sotto `/api/v1/aziende/{aziendaId}`.

### D7. Elenchi
Query comune: `?q=&ordina=campo|-campo&pagina=1&dimensione=50&attivi=true`.
Risposta `{ elementi: [], totale: 0 }`. Campi di ordinamento in lista chiusa per ogni elenco.
Dimensione massima 200. Frontend: componente `app-elenco` su `CdkTable`, stato nella query
string così il tasto Indietro lo ripristina; sotto 768 px mostra schede invece di righe.

`app-campo-ricerca`: scelta con ricerca sul server su `CdkOverlay`, usabile solo da tastiera
(frecce, Invio, Esc), con voce «+ Nuovo…» opzionale. Serve a tutti i moduli successivi.

### D8. Navigazione
Area Gestione: `ion-split-pane` con menu laterale da 992 px, a scomparsa sotto. Area Officina:
schede in basso. L'Amministratore con `RegistraOre` può passare da un'area all'altra.

### D9. Backup
Workflow GitHub Actions pianificato alle 02:17 UTC: `pg_dump -Fc` con la connessione diretta,
caricamento su R2 in `backup/giornalieri/`; il primo del mese anche in `backup/mensili/`.
Ciclo di vita del bucket: 30 giorni per i giornalieri, 12 mesi per i mensili. Versione di
`pg_dump` uguale o superiore a quella del server. Il bucket R2 è privato, in giurisdizione UE.
Neon Free conserva solo 6 ore di storico: senza questa copia un errore scoperto il giorno dopo
non sarebbe recuperabile.

### D10. Archivio file e unità di misura
`IArchivioFile` (salva, leggi, elenca, elimina, URL firmato a scadenza) con implementazione R2
via API S3 e una su cartella locale per sviluppo e test. In questa change serve a leggere la data
dell'ultimo backup; da `add-preventivi` conserva i PDF.

`UnitaMisura`: si aggiunge `Decimali smallint NOT NULL default 0, CHECK 0..3`. Iniziali: h 2, pz 0,
m 2, m² 2, m³ 3, kg 3, l 2, conf 0, rotolo 0.

## Risks / Trade-offs

- GitHub può sospendere i workflow pianificati dei repository inattivi: il workflow avvisa per
  email se fallisce e la pagina Impostazioni mostra la data dell'ultimo backup.
- `pg_dump` consuma il traffico in uscita gratuito di Neon (5 GB al mese): con un database
  vicino a 1 GB il backup giornaliero lo supererebbe. Va ricontrollato sopra i 150 MB.
- Rimuovere e poi recuperare codice costa qualche conflitto, ma evita di mantenere test e
  schermate di funzioni non visibili.
