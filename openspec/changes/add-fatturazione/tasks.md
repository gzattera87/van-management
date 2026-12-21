## 1. Preparazione

- [x] 1.1 Scaricare da fatturapa.gov.it XSD e allegato in vigore; annotare versione e data nel design
- [x] 1.2 Farsi dare da Mattia l'ultimo numero usato, il formato della numerazione e due XML emessi con Odoo (spostato in `verifica-xml-fatture`)
- [x] 1.3 Chiedere al commercialista: nature usate, bollo, modalità di scomputo degli acconti, termini (spostato in `verifica-xml-fatture`)

## 2. Backend

- [x] 2.1 Entità e migration `Fatture`; nuove colonne di `Aziende`
- [x] 2.2 Impostazioni fiscali e ultimo numero usato
- [x] 2.3 Elenco chiuso delle nature, con controllo delle aliquote esistenti
- [x] 2.4 `CalcolatoreFattura` puro: acconto, saldo, sconto, storni
- [x] 2.5 Bozze: libera, acconto, saldo; salvataggio con `xmin`
- [x] 2.6 `GeneratoreFatturaPa` puro e validazione XSD
- [x] 2.7 Emissione in transazione con numero, XML e PDF
- [x] 2.8 Nota di credito totale e parziale
- [x] 2.9 Stati sul portale e correzione di una scartata
- [x] 2.10 Creazione delle scadenze d'incasso
- [x] 2.11 PDF di cortesia in `IGeneratorePdf`
- [x] 2.12 Esportazione mensile in zip con registro Excel

## 3. Frontend

- [x] 3.1 Elenco fatture con filtri e totali
- [x] 3.2 Editor della bozza e scheda del documento emesso
- [x] 3.3 Pulsanti Acconto e Saldo nella commessa, con residuo da fatturare
- [x] 3.4 Riquadro "Da caricare sul portale" nella pagina iniziale
- [x] 3.5 Impostazioni per la fattura elettronica

## 4. Test

- [x] 4.1 Esempio numerico del design D2 e casi con arrotondamenti a tre aliquote
- [x] 4.2 XML validi sullo schema: privato, azienda, estero, natura, sconto, acconto, saldo, nota di credito
- [x] 4.3 Due emissioni contemporanee: numeri diversi e consecutivi
- [x] 4.4 Errore nell'archivio durante l'emissione: numero non consumato
- [x] 4.5 Dati mancanti del cliente, data futura, data precedente all'ultima emessa
- [x] 4.6 Nota di credito oltre il residuo → 409
- [x] 4.7 Isolamento tra aziende e permessi

## 5. Verifica esterna

- [x] 5.1 Controllare tre XML di prova con lo strumento di verifica del portale (spostato in `verifica-xml-fatture`)
- [x] 5.2 Approvazione del commercialista, con data annotata qui (spostato in `verifica-xml-fatture`)
- [x] 5.3 Adesione di Mattia al servizio di conservazione dell'Agenzia delle Entrate (spostato in `verifica-xml-fatture`)
- [x] 5.4 Esportare da Odoo fatture in XML e PDF prima della disdetta (spostato in `verifica-xml-fatture`)
