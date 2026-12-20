## 1. Preparazione

- [ ] 1.1 Rivedere i modelli del design D2 con il tecnico delle pratiche e annotare data e correzioni
- [ ] 1.2 Verificare se sono uscite circolari successive a ottobre 2026

## 2. Backend

- [ ] 2.1 Entità e migration `Fascicoli`; colonne `LunghezzaMm` e `PrimaImmatricolazione` di `Veicoli`
- [ ] 2.2 Modelli, con dati iniziali e stato di conferma
- [ ] 2.3 Fascicolo da modello, voci aggiunte a mano, esito
- [ ] 2.4 Allegati e collegamento alle foto
- [ ] 2.5 Zip in streaming
- [ ] 2.6 `CalcolatorePeso` con componenti senza peso
- [ ] 2.7 Conferma alla consegna ed elenco dei fascicoli incompleti

## 3. Frontend

- [ ] 3.1 Configurazione dei modelli
- [ ] 3.2 Scheda Fascicolo nella commessa, con avanzamento e allegati
- [ ] 3.3 Riquadro del peso in commessa e preventivo
- [ ] 3.4 Nuovi campi del veicolo
- [ ] 3.5 Fascicoli incompleti nella pagina iniziale

## 4. Test

- [ ] 4.1 Modifica di un modello: fascicoli esistenti invariati
- [ ] 4.2 Allegato con contenuto non ammesso, oltre 10 MB
- [ ] 4.3 Esempio numerico del design D3, masse mancanti, componenti senza peso
- [ ] 4.4 Consegna con voci mancanti: conferma richiesta
- [ ] 4.5 Isolamento tra aziende e permessi, URL firmati compresi
- [ ] 4.6 e2e: fascicolo creato, allegato caricato, zip scaricato
