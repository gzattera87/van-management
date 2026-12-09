## 1. Backend — periodi

- [x] 1.1 Entità `PeriodoMensile`, `RegistroPeriodo`, `ReportClienteMese`; enum `StatoPeriodo`, `StatoFatturazione`
- [x] 1.2 Migration `ChiusuraMensile`
- [x] 1.3 Implementazione di `IStatoPeriodo` (anche per spostamento di data; copia giornata e proposte la useranno con add-inserimento-rapido)
- [x] 1.4 Endpoint transizioni di stato con registro e motivo obbligatorio per la riapertura

## 2. Backend — verifica e ricalcolo

- [x] 2.1 `VerificaMeseService`: GiornoSenzaOre con festività nazionali, DistanzaMancante, TrasfertaDoppia
- [x] 2.2 Anomalie GiornataLunga, ClienteDaVerificare, PrezziNonAggiornati (PropostaInAttesa arriva con add-inserimento-rapido)
- [x] 2.3 Chiavi stabili e "ignora"
- [x] 2.4 Ricalcolo con simulazione e applicazione transazionale
- [x] 2.5 Chiusura: controllo bloccanti, conferma anomalie, upsert di `ReportClienteMese` con IVA

## 3. Backend — report

- [x] 3.1 `ReportClienteBuilder` (modello unico)
- [x] 3.2 Endpoint riepilogo e report JSON
- [x] 3.3 PDF dettagliato e sintetico con QuestPDF, opzione nascondi tariffe, dicitura PROVVISORIO
- [x] 3.4 Export Excel con ClosedXML (Riepilogo + Dettaglio)
- [x] 3.5 Stato di fatturazione e avviso totale cambiato
- [x] 3.6 Dockerfile: dipendenze native per QuestPDF/SkiaSharp

## 4. Frontend

- [x] 4.1 Scheda Mese: selettore, stepper di stato, azioni
- [x] 4.2 Card anomalie con link e "Ignora"
- [x] 4.3 Modale ricalcolo con anteprima
- [x] 4.4 Elenco clienti del mese e pagina report
- [x] 4.5 PDF: download e condivisione (Web Share con file)
- [x] 4.6 Stato di fatturazione e avvisi
- [x] 4.7 Indicazione "mese chiuso" nelle schede Oggi e Storico dell'operatore

## 5. Test

- [x] 5.1 Transizioni ammesse/non ammesse; riapertura senza motivo → 400
- [x] 5.2 Modifiche per stato e ruolo (matrice Aperto/InVerifica/Chiuso × Operatore/Admin)
- [x] 5.3 Ogni tipo di anomalia con dati costruiti ad hoc
- [x] 5.4 Ricalcolo: simulazione non salva; applicazione aggiorna tutti gli interventi
- [x] 5.5 Chiusura bloccata da cliente DaVerificare; richiede conferma con anomalie
- [x] 5.6 Somma righe report = imponibile; IVA arrotondata; coerenza JSON/Excel
- [x] 5.7 Riapertura/richiusura conserva lo stato Fatturato e segnala il totale cambiato
- [x] 5.8 PDF generato non vuoto con nome file corretto
- [x] 5.9 Operatore su tutti gli endpoint `/admin/periodi/*` → 403
- [x] 5.11 Isolamento: stati, anomalie, report e PDF limitati all'azienda corrente
- [x] 5.10 e2e: percorso completo verifica → ricalcolo → chiusura → PDF → fatturato
