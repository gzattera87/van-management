## 1. Backend

- [x] 1.1 Entità e migration `Soggetti`
- [x] 1.2 Validatori: partita IVA, codice fiscale, codice SDI, forma del soggetto
- [x] 1.3 CRUD soggetti con filtro per ruolo e ricerca
- [x] 1.4 Segnalazione dei soggetti simili
- [x] 1.5 Contatti, diario, prossimi contatti
- [x] 1.6 Articoli per fornitore con preferito unico
- [x] 1.7 Tracciati di importazione clienti e fornitori

## 2. Frontend

- [x] 2.1 Elenco con schede Clienti, Potenziali, Fornitori
- [x] 2.2 Scheda soggetto: dati, contatti, diario
- [x] 2.3 Riquadro "Da ricontattare" nella pagina iniziale di Gestione
- [x] 2.4 Fornitori nella scheda articolo
- [x] 2.5 Creazione rapida da `app-campo-ricerca`

## 3. Test

- [x] 3.1 Soggetto insieme cliente e fornitore, presente in entrambi gli elenchi
- [x] 3.2 Potenziale con solo nome e telefono; passaggio a cliente
- [x] 3.3 Partita IVA errata, duplicata, estera
- [x] 3.4 Un solo fornitore preferito per articolo
- [x] 3.5 Isolamento tra aziende e permessi
- [x] 3.6 e2e: crea un potenziale, registra una nota, ritrovalo tra i da ricontattare
