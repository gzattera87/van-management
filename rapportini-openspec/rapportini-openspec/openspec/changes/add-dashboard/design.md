## Decisions

### Endpoint (tutti `?dal=2026-01&al=2026-12`)
| Metodo | Path | Response |
|---|---|---|
| GET | /api/v1/aziende/{aziendaId}/admin/dashboard/andamento | `[ { mese, imponibile, minuti, provvisorio, imponibileAnnoPrima } ]` |
| GET | /api/v1/aziende/{aziendaId}/admin/dashboard/clienti | `[ { clienteId, nome, imponibile, minuti, euroOra } ]` |
| GET | /api/v1/aziende/{aziendaId}/admin/dashboard/attivita | `[ { tipoAttivitaId, nome, minuti, importo } ]` |
| GET | /api/v1/aziende/{aziendaId}/admin/dashboard/dipendenti | `[ { dipendenteId, nome, minuti, importoManodopera, costoInterno, margine } ]` |
| GET | /api/v1/aziende/{aziendaId}/admin/dashboard/trasferte | `{ km, importo, incidenzaPercentuale }` |
| GET | /api/v1/aziende/{aziendaId}/admin/dashboard/attrezzature | `[ { attrezzaturaId, nome, tipoCosto, quantita, importo } ]` |

Il costo interno usa il valore attuale di `CostoInternoOrario` (non storicizzato:
è un indicatore gestionale, non un dato di fatturazione).
Query con `GROUP BY date_trunc('month', Data)`; nessuna cache (volumi piccoli).

### Frontend
Scheda Dashboard con selettore intervallo, card KPI in alto (imponibile, ore,
€/ora medio, margine), grafico a barre per mese, tabelle ordinabili per clienti,
attività, dipendenti, attrezzature.
