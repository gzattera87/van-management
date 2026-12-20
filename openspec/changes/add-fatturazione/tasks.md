## 1. Preparazione

- [ ] 1.1 Scaricare da fatturapa.gov.it XSD e allegato in vigore; annotare versione e data nel design
- [ ] 1.2 Farsi dare da Mattia l'ultimo numero usato, il formato della numerazione e due XML emessi con Odoo
- [ ] 1.3 Chiedere al commercialista: nature usate, bollo, modalità di scomputo degli acconti, termini

## 2. Backend

- [ ] 2.1 Entità e migration `Fatture`; nuove colonne di `Aziende`
- [ ] 2.2 Impostazioni fiscali e ultimo numero usato
- [ ] 2.3 Elenco chiuso delle nature, con controllo delle aliquote esistenti
- [ ] 2.4 `CalcolatoreFattura` puro: acconto, saldo, sconto, storni
- [ ] 2.5 Bozze: libera, acconto, saldo; salvataggio con `xmin`
- [ ] 2.6 `GeneratoreFatturaPa` puro e validazione XSD
- [ ] 2.7 Emissione in transazione con numero, XML e PDF
- [ ] 2.8 Nota di credito totale e parziale
- [ ] 2.9 Stati sul portale e correzione di una scartata
- [ ] 2.10 Creazione delle scadenze d'incasso
- [ ] 2.11 PDF di cortesia in `IGeneratorePdf`
- [ ] 2.12 Esportazione mensile in zip con registro Excel

## 3. Frontend

- [ ] 3.1 Elenco fatture con filtri e totali
- [ ] 3.2 Editor della bozza e scheda del documento emesso
- [ ] 3.3 Pulsanti Acconto e Saldo nella commessa, con residuo da fatturare
- [ ] 3.4 Riquadro "Da caricare sul portale" nella pagina iniziale
- [ ] 3.5 Impostazioni per la fattura elettronica

## 4. Test

- [ ] 4.1 Esempio numerico del design D2 e casi con arrotondamenti a tre aliquote
- [ ] 4.2 XML validi sullo schema: privato, azienda, estero, natura, sconto, acconto, saldo, nota di credito
- [ ] 4.3 Due emissioni contemporanee: numeri diversi e consecutivi
- [ ] 4.4 Errore nell'archivio durante l'emissione: numero non consumato
- [ ] 4.5 Dati mancanti del cliente, data futura, data precedente all'ultima emessa
- [ ] 4.6 Nota di credito oltre il residuo → 409
- [ ] 4.7 Isolamento tra aziende e permessi

## 5. Verifica esterna

- [ ] 5.1 Controllare tre XML di prova con lo strumento di verifica del portale
- [ ] 5.2 Approvazione del commercialista, con data annotata qui
- [ ] 5.3 Adesione di Mattia al servizio di conservazione dell'Agenzia delle Entrate
- [ ] 5.4 Esportare da Odoo fatture in XML e PDF prima della disdetta
