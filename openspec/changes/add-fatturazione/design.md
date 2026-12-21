## Context

Riferimenti, letti a dicembre 2026:
- [Specifiche tecniche 1.9.1](https://www.fiscoetasse.com/files/21704/e-fatture-specifiche-tecniche191-2026.pdf), in uso dal 15 maggio 2026.
- [Versione 1.10](https://www.studiopizzano.it/fattura-elettronica-specifiche-tecniche-1-10-codice-rf21-testo-unico-iva-2027/),
  pubblicata il 20 novembre 2026 e utilizzabile dall'**11 gennaio 2027**: adegua i riferimenti normativi al Testo
  unico IVA (D.Lgs. 10/2026). I codici restano gli stessi, le diciture che citano il DPR 633/1972 vanno aggiornate.

All'inizio della change si scaricano XSD e allegato aggiornati da fatturapa.gov.it: questo documento
riporta i controlli principali, non sostituisce l'allegato.

**Schema in uso**: FatturaPA `1.2.2` (XSD ufficiale, scaricato da fatturapa.gov.it il 20 dicembre 2026; non ne esiste uno
più recente: le specifiche tecniche 1.10 non cambiano lo schema). Il file è nel repository, in
`backend/src/Allestimenti.Domain/FatturaPa/Schema/`, insieme a quello delle firme, ed è incorporato nell'assembly: la
validazione non usa la rete.

## Goals / Non-Goals

**Goals**: nessuna fattura con numero ma senza XML valido; stessi totali del preventivo accettato.

**Non-Goals**: invio automatico allo SdI e lettura delle notifiche; fatture alla Pubblica Amministrazione; fattura
semplificata; ritenute, casse, split payment; fattura differita con DDT; registri IVA e liquidazioni.

## Decisions

### D1. Modello

`TipoDocumento` si estende con `Fattura = 3` e `FileFattura = 5`.

`Fattura`
| Colonna | Tipo | Note |
|---|---|---|
| Id, AziendaId | int | |
| Tipo | smallint | Fattura 1 (TD01), Acconto 2 (TD02), NotaCredito 3 (TD04) |
| Stato | smallint | Bozza 1, Emessa 2, Caricata 3, Scartata 4 |
| Anno, Numero | smallint, int | Numero NULL in Bozza; UNIQUE (AziendaId, Anno, Numero) |
| NumeroStampato | varchar(20) | prefisso + numero + "/" + anno, come nell'XML |
| Data | date | |
| SoggettoId, CommessaId | int | CommessaId NULL per una fattura libera |
| FatturaOrigineId | int | obbligatorio per NotaCredito |
| DatiCliente | jsonb | fotografia dei dati fiscali all'emissione |
| Causale, Note | varchar(200), varchar(2000) | Note solo nel PDF |
| ModalitaPagamento | varchar(4) | MP01, MP05, MP08, MP12 |
| BolloVirtuale | bool | |
| Imponibile, Iva, Totale | numeric(12,2) | sempre positivi, anche per TD04 |
| NomeFile | varchar(50) | UNIQUE |
| ChiaveXml, ChiavePdf | varchar(200) | |
| EmessaIl, CaricataIl, MotivoScarto | | |
| audit, xmin | | |

`RigaFattura`: FatturaId, Tipo (Normale 1, Sconto 2, StornoAcconto 3, Descrittiva 4), Descrizione varchar(1000),
UnitaMisura varchar(10), Quantita numeric(10,3), PrezzoUnitario numeric(12,2), ScontoPercento, AliquotaIvaId,
PercentualeIva, NaturaIva, RiferimentoNormativo, Importo numeric(12,2), FatturaAccontoId NULL, Ordine.

`Scadenza` (`IDiAzienda`), già generale perché `add-scadenzario` la estenderà ai pagamenti: Id, AziendaId, Verso
(Incasso 1, Pagamento 2), FatturaId NULL, SoggettoId, Descrizione varchar(200), Data date, Importo numeric(12,2).

Una nota di credito crea una scadenza d'incasso con importo negativo, alla data del documento.

`Azienda`: RegimeFiscale varchar(4) default `RF01`, ReaUfficio char(2), ReaNumero varchar(20), CapitaleSociale
numeric(12,2), SocioUnico bool NULL, InLiquidazione bool, PrefissoFattura varchar(6), GiorniPagamento smallint.

### D2. Righe dal lavoro
**Acconto** di importo A: una riga per aliquota, ripartendo A in proporzione agli imponibili della commessa;
l'ultima aliquota prende il resto, così la somma è esatta.

**Saldo**: le righe del preventivo e delle varianti accettate, poi una riga Sconto per aliquota se c'è lo sconto
finale, poi una riga StornoAcconto negativa per aliquota e per ogni acconto emesso e non stornato.
```
sconto per aliquota = imponibile aliquota − lordo aliquota        (negativo)
iva per aliquota    = arrotonda(Σ importi × percentuale / 100)
```
Esempio: imponibili 950,00 al 22% e 190,00 al 10%, totale 1.368,00. Acconto del 30%, 342,00: righe da 285,00 e
57,00, IVA 62,70 e 5,70, totale **410,40**. Saldo: 665,00 e 133,00, IVA 146,30 e 13,30, totale **957,60**.
La somma è 1.368,00. Con altri importi può restare un centesimo di differenza sull'IVA: è ammesso, ogni
documento arrotonda per sé.

Lo sconto finale diventa una riga, e non uno sconto di documento, perché il controllo 00422 confronta l'imponibile
con la somma delle righe.

### D3. Emissione
In una transazione: controlli → numero da `Numeratori` → `DatiCliente` → XML → validazione XSD → salvataggio di
XML e PDF in archivio → commit. Se un passo fallisce il numero non è consumato. Regole:
- `Data` non futura e non precedente all'ultima fattura emessa nello stesso anno: così numeri e date crescono insieme.
- Serie unica per fatture e note di credito.
- L'ultimo numero usato altrove si imposta per anno nelle Impostazioni, solo prima della prima emissione dell'anno.

### D4. XML (`GeneratoreFatturaPa`, puro, in Domain)
- `FormatoTrasmissione` FPR12. `CodiceDestinatario`: codice SDI del cliente, altrimenti `0000000` con `PECDestinatario` se
  c'è; `XXXXXXX` per clienti esteri. Nome e cognome per i privati, denominazione per gli altri.
- `DettaglioLinee`: sconto come `ScontoMaggiorazione` SC in percentuale. Quantità con 3 decimali, prezzi con 2.
- `DatiFattureCollegate`: gli acconti nel saldo, la fattura d'origine nella nota di credito.
- Testi ripuliti dai caratteri non ammessi. Riga Descrittiva: quantità assente, importo 0.
- Nessuna firma: tra privati non è obbligatoria.
- Nome file: `IT{codice fiscale dell'azienda}_{progressivo}.xml`. Il progressivo ha 5 caratteri in base 36, da un
  numeratore che non si azzera e parte da `A0000`, per non ripetere nomi già usati da Odoo.

Controlli applicati prima dello schema, con messaggi comprensibili:
| Codice SdI | Regola |
|---|---|
| 00400, 00401 | natura se e solo se l'aliquota è 0 |
| 00403 | data non futura |
| 00418 | data non precedente ai documenti collegati |
| 00421 | imposta = imponibile × aliquota, ± 1 centesimo |
| 00422 | imponibile = somma delle righe, ± 1 euro |
| 00423 | totale riga = prezzo scontato × quantità, ± 1 centesimo |
| 00445 | nature N2, N3 e N6 senza sottocodice non ammesse |

### D5. Dati del cliente
All'emissione servono: indirizzo completo; partita IVA o codice fiscale; CAP di 5 cifre per l'Italia. Se manca qualcosa
→ 400 con l'elenco e il collegamento alla scheda. Cliente di Forma Ente con codice SDI di 6 caratteri: è una
Pubblica Amministrazione → 400 "Fatture alla PA non gestite".

### D6. Bollo
Se la somma degli importi senza imposta soggetti a bollo supera 77,47 €, l'app propone `BolloVirtuale`. Quali nature
siano soggette, e se addebitarlo al cliente, lo conferma il commercialista.

### D7. Stato sul portale
Emessa → Caricata (a mano) oppure Scartata, con motivo. Una Scartata si corregge: torna modificabile mantenendo
numero e data, e alla nuova emissione prende un nuovo nome file. L'app avvisa dopo 8 giorni di fatture emesse e non
caricate, perché la trasmissione ha un termine (12 giorni per la fattura immediata, da confermare con il
commercialista). Una fattura Caricata non si modifica più: serve una nota di credito.

### D8. Endpoint
Sotto `/api/v1/aziende/{aziendaId}/gestione`.

| Metodo | Path |
|---|---|
| GET, POST | /fatture |
| GET, PUT, DELETE | /fatture/{id} (PUT e DELETE solo in bozza) |
| POST | /commesse/{id}/fatture/acconto `{ rataId? , importo? }` · /commesse/{id}/fatture/saldo |
| POST | /fatture/{id}/emetti · /caricata · /scartata · /correggi |
| POST | /fatture/{id}/nota-credito `{ righe? }` |
| GET | /fatture/{id}/xml · /fatture/{id}/pdf |
| GET | /fatture/da-caricare |
| GET | /fatture/esporta?anno=&mese= |

## Risks / Trade-offs

- **Correttezza fiscale**: l'app controlla la forma, non la scelta di aliquote e nature.
- **Passaggio a gennaio 2027**: si implementa sullo schema 1.10; l'Agenzia lo dichiara retrocompatibile.
- **Conservazione a norma**: l'archivio R2 non la sostituisce. È gratuita sul portale, previa adesione.
- Non si leggono le notifiche dello SdI: se Mattia non segna gli scarti, l'app crede valida la fattura.
