## 1. Infrastruttura

- [x] 1.1 Abilitare Cloud Messaging e Cloud Scheduler; chiave VAPID; account di servizio per lo Scheduler
- [x] 1.2 Aggiornare workflow di deploy e `docs/setup-firebase-gcp.md`

## 2. Backend

- [x] 2.1 Migration `Pianificazione` e vincoli sulle fasi, con controllo dei cicli
- [x] 2.2 Lavori pianificati: creazione, modifica, spostamento, eliminazione
- [x] 2.3 Avanzamento, elenco "da pianificare", occupazione, posti
- [x] 2.4 Simulatore adattato e conferma
- [x] 2.5 Agenda e collegamento con le ore
- [x] 2.6 Feed iCalendar e gestione del link
- [x] 2.7 Dispositivi, invio delle notifiche, promemoria giornaliero e mensile

## 3. Frontend

- [x] 3.1 Griglia settimanale con trascinamento, elenco su schermi stretti
- [x] 3.2 Colonna "Da pianificare" e anteprima della simulazione
- [x] 3.3 Vista mensile con occupazione e posti in officina
- [x] 3.4 Vincoli delle fasi nella scheda commessa
- [x] 3.5 Agenda nella scheda Oggi dell'Officina, anche senza rete
- [x] 3.6 Profilo: notifiche, promemoria, calendario

## 4. Test

- [x] 4.1 Simulatore: capienza, scadenze, precedenze, continuità, determinismo
- [x] 4.2 Avanzamento con ore registrate, fase fatta, lavoro passato senza ore
- [x] 4.3 Occupazione con assenze e part-time; tipo di assenza non esposto all'Ufficio
- [x] 4.4 Posti: arrivo e consegna previsti e reali, date mancanti
- [x] 4.5 Endpoint dei promemoria senza token valido → 401
- [x] 4.6 Token del calendario revocato o di un dipendente disattivato → 404
- [x] 4.7 Isolamento tra aziende e permessi
- [x] 4.8 e2e: pianifica, l'Operatore vede l'agenda e registra le ore
