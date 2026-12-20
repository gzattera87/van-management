## 1. Backend

- [x] 1.1 `Numeratore` con test di concorrenza
- [x] 1.2 Entità e migration `Preventivi`
- [x] 1.3 `CalcolatorePreventivo` puro
- [x] 1.4 Creazione, salvataggio della bozza con `xmin`, eliminazione
- [x] 1.5 Copia dei valori da articolo, assieme e lavorazione
- [x] 1.6 Transizioni di stato, revisione, duplicazione
- [x] 1.7 Accettazione con opzioni scelte e passaggio a cliente
- [x] 1.8 Conferma della libreria PDF, `IGeneratorePdf`, modello completo e rapido
- [x] 1.9 Archiviazione del PDF e URL firmato

## 2. Frontend

- [x] 2.1 Elenco con filtri per stato, cliente e scadenza
- [x] 2.2 Editor da tastiera (design D6)
- [x] 2.3 Modalità rapida
- [x] 2.4 Riepilogo con totali, IVA per aliquota, margine e avvisi
- [x] 2.5 Salvataggio automatico con stato e gestione del conflitto
- [x] 2.6 Azioni: anteprima, invia, accetta, rifiuta, revisiona, duplica
- [x] 2.7 Preventivi nelle schede di soggetto e veicolo

## 3. Test

- [x] 3.1 Esempio numerico del design D2; arrotondamenti con tre aliquote
- [x] 3.2 Opzioni escluse, poi scelte all'accettazione
- [x] 3.3 Cambio di listino: preventivo invariato
- [x] 3.4 Modifica di un preventivo inviato → 409; conflitto `xmin` → 409
- [x] 3.5 Il PDF non contiene costi, margine né note interne
- [x] 3.6 Isolamento tra aziende e permessi
- [x] 3.7 e2e: preventivo rapido scritto con la sola tastiera

## 4. Prova sul campo

- [x] 4.1 Con Mattia: riscrivere due preventivi veri, uno completo e uno di manutenzione
- [x] 4.2 Annotare tempi e difficoltà e correggere prima di archiviare la change
