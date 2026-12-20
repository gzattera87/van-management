## 1. Backend

- [ ] 1.1 `Numeratore` con test di concorrenza
- [ ] 1.2 Entità e migration `Preventivi`
- [ ] 1.3 `CalcolatorePreventivo` puro
- [ ] 1.4 Creazione, salvataggio della bozza con `xmin`, eliminazione
- [ ] 1.5 Copia dei valori da articolo, assieme e lavorazione
- [ ] 1.6 Transizioni di stato, revisione, duplicazione
- [ ] 1.7 Accettazione con opzioni scelte e passaggio a cliente
- [ ] 1.8 Conferma della libreria PDF, `IGeneratorePdf`, modello completo e rapido
- [ ] 1.9 Archiviazione del PDF e URL firmato

## 2. Frontend

- [ ] 2.1 Elenco con filtri per stato, cliente e scadenza
- [ ] 2.2 Editor da tastiera (design D6)
- [ ] 2.3 Modalità rapida
- [ ] 2.4 Riepilogo con totali, IVA per aliquota, margine e avvisi
- [ ] 2.5 Salvataggio automatico con stato e gestione del conflitto
- [ ] 2.6 Azioni: anteprima, invia, accetta, rifiuta, revisiona, duplica
- [ ] 2.7 Preventivi nelle schede di soggetto e veicolo

## 3. Test

- [ ] 3.1 Esempio numerico del design D2; arrotondamenti con tre aliquote
- [ ] 3.2 Opzioni escluse, poi scelte all'accettazione
- [ ] 3.3 Cambio di listino: preventivo invariato
- [ ] 3.4 Modifica di un preventivo inviato → 409; conflitto `xmin` → 409
- [ ] 3.5 Il PDF non contiene costi, margine né note interne
- [ ] 3.6 Isolamento tra aziende e permessi
- [ ] 3.7 e2e: preventivo rapido scritto con la sola tastiera

## 4. Prova sul campo

- [ ] 4.1 Con Mattia: riscrivere due preventivi veri, uno completo e uno di manutenzione
- [ ] 4.2 Annotare tempi e difficoltà e correggere prima di archiviare la change
