## 1. Backend

- [x] 1.1 Entità, enum, `TipoDocumento.Commessa`, migration `Commesse`
- [x] 1.2 `EsplosoreBudget` con sottodistinte, scarto e costi mancanti
- [x] 1.3 Apertura da preventivo e apertura di un Intervento, con numerazione in transazione
- [x] 1.4 Elenco, scheda e modifica con `xmin`
- [x] 1.5 Transizioni di stato
- [x] 1.6 Fasi: modifica dell'elenco e cambio di stato
- [x] 1.7 Piano degli acconti e saldo calcolato
- [x] 1.8 Varianti: creazione, quantità negative, effetti dell'accettazione
- [x] 1.9 `IGeneratorePdf.ConfermaOrdine` e archiviazione
- [x] 1.10 Foto: caricamento, miniature, URL firmati, eliminazione, spazio occupato
- [x] 1.11 Endpoint per tutti i ruoli, con DTO propri
- [x] 1.12 Estendere `VerificaUtilizzo` a soggetti, veicoli, articoli e lavorazioni

## 2. Frontend

- [x] 2.1 Voce di menu ed elenco commesse con filtri per stato, tipo e cliente
- [x] 2.2 Scheda commessa: dati, budget, fasi, acconti, varianti, foto
- [x] 2.3 "Apri commessa" dal preventivo accettato e creazione rapida di un Intervento
- [x] 2.4 Editor del preventivo in modalità variante
- [x] 2.5 Officina: scheda Lavori, dettaglio, cambio di stato delle fasi
- [x] 2.6 Officina: scatto, riduzione e invio delle foto
- [x] 2.7 Commesse nelle schede di soggetto e veicolo

## 3. Test

- [x] 3.1 Esplosione: assieme con sottodistinta, scarto, manodopera in ore, costo mancante
- [x] 3.2 Un preventivo non apre due commesse; dopo l'annullamento può riaprirne una
- [x] 3.3 Matrice delle transizioni di stato
- [x] 3.4 Variante positiva e negativa: budget, ricavo e fasi
- [x] 3.5 Saldo dopo acconti e varianti
- [x] 3.6 Nessun importo nei DTO per l'Operatore
- [x] 3.7 Foto: formato non ammesso, dimensione, EXIF assente, permessi di eliminazione
- [x] 3.8 Isolamento tra aziende
- [x] 3.9 e2e: preventivo accettato → commessa → fase segnata come fatta in Officina
