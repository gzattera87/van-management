## 1. Preparazione

- [ ] 1.1 Rivedere i modelli del design D2 con il tecnico delle pratiche e annotare data e correzioni
- [ ] 1.2 Verificare se sono uscite circolari successive a ottobre 2026

## 2. Backend

- [x] 2.1 Entità e migration `Fascicoli`; colonne `LunghezzaMm` e `PrimaImmatricolazione` di `Veicoli`
- [x] 2.2 Modelli, con dati iniziali e stato di conferma
- [x] 2.3 Fascicolo da modello, voci aggiunte a mano, esito
- [x] 2.4 Allegati e collegamento alle foto
- [x] 2.5 Zip in streaming
- [x] 2.6 `CalcolatorePeso` con componenti senza peso
- [x] 2.7 Conferma alla consegna ed elenco dei fascicoli incompleti

## 3. Frontend

- [x] 3.1 Configurazione dei modelli
- [x] 3.2 Scheda Fascicolo nella commessa, con avanzamento e allegati
- [x] 3.3 Riquadro del peso in commessa e preventivo
- [x] 3.4 Nuovi campi del veicolo
- [x] 3.5 Fascicoli incompleti nella pagina iniziale

## 4. Test

- [x] 4.1 Modifica di un modello: fascicoli esistenti invariati
- [x] 4.2 Allegato con contenuto non ammesso, oltre 10 MB
- [x] 4.3 Esempio numerico del design D3, masse mancanti, componenti senza peso
- [x] 4.4 Consegna con voci mancanti: conferma richiesta
- [x] 4.5 Isolamento tra aziende e permessi, URL firmati compresi
- [x] 4.6 e2e: fascicolo creato, allegato caricato, zip scaricato
