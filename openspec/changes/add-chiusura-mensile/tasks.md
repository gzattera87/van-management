## 1. Backend — periodi

- [ ] 1.1 Entità `PeriodoMensile`, `RegistroPeriodo`, `ReportClienteMese`; enum `StatoPeriodo`, `StatoFatturazione`
- [ ] 1.2 Migration `ChiusuraMensile`
- [ ] 1.3 Implementazione di `IStatoPeriodo` (anche per spostamento di data, copia giornata e proposte)
- [ ] 1.4 Endpoint transizioni di stato con registro e motivo obbligatorio per la riapertura

## 2. Backend — verifica e ricalcolo

- [ ] 2.1 `VerificaMeseService`: GiornoSenzaOre con festività nazionali, DistanzaMancante, TrasfertaDoppia
- [ ] 2.2 Anomalie PropostaInAttesa, GiornataLunga, ClienteDaVerificare, PrezziNonAggiornati
- [ ] 2.3 Chiavi stabili e "ignora"
- [ ] 2.4 Ricalcolo con simulazione e applicazione transazionale
- [ ] 2.5 Chiusura: controllo bloccanti, conferma anomalie, upsert di `ReportClienteMese` con IVA

## 3. Backend — report

- [ ] 3.1 `ReportClienteBuilder` (modello unico)
- [ ] 3.2 Endpoint riepilogo e report JSON
- [ ] 3.3 PDF dettagliato e sintetico con QuestPDF, opzione nascondi tariffe, dicitura PROVVISORIO
- [ ] 3.4 Export Excel con ClosedXML (Riepilogo + Dettaglio)
- [ ] 3.5 Stato di fatturazione e avviso totale cambiato
- [ ] 3.6 Dockerfile: dipendenze native per QuestPDF/SkiaSharp

## 4. Frontend

- [ ] 4.1 Scheda Mese: selettore, stepper di stato, azioni
- [ ] 4.2 Card anomalie con link e "Ignora"
- [ ] 4.3 Modale ricalcolo con anteprima
- [ ] 4.4 Elenco clienti del mese e pagina report
- [ ] 4.5 PDF: download e condivisione (Web Share con file)
- [ ] 4.6 Stato di fatturazione e avvisi
- [ ] 4.7 Indicazione "mese chiuso" nelle schede Oggi e Storico dell'operatore

## 5. Test

- [ ] 5.1 Transizioni ammesse/non ammesse; riapertura senza motivo → 400
- [ ] 5.2 Modifiche per stato e ruolo (matrice Aperto/InVerifica/Chiuso × Operatore/Admin)
- [ ] 5.3 Ogni tipo di anomalia con dati costruiti ad hoc
- [ ] 5.4 Ricalcolo: simulazione non salva; applicazione aggiorna tutti gli interventi
- [ ] 5.5 Chiusura bloccata da cliente DaVerificare; richiede conferma con anomalie
- [ ] 5.6 Somma righe report = imponibile; IVA arrotondata; coerenza JSON/Excel
- [ ] 5.7 Riapertura/richiusura conserva lo stato Fatturato e segnala il totale cambiato
- [ ] 5.8 PDF generato non vuoto con nome file corretto
- [ ] 5.9 Operatore su tutti gli endpoint `/admin/periodi/*` → 403
- [ ] 5.11 Isolamento: stati, anomalie, report e PDF limitati all'azienda corrente
- [ ] 5.10 e2e: percorso completo verifica → ricalcolo → chiusura → PDF → fatturato
