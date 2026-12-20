## 1. Backend

- [ ] 1.1 Entità e migration `Soggetti`
- [ ] 1.2 Validatori: partita IVA, codice fiscale, codice SDI, forma del soggetto
- [ ] 1.3 CRUD soggetti con filtro per ruolo e ricerca
- [ ] 1.4 Segnalazione dei soggetti simili
- [ ] 1.5 Contatti, diario, prossimi contatti
- [ ] 1.6 Articoli per fornitore con preferito unico
- [ ] 1.7 Tracciati di importazione clienti e fornitori

## 2. Frontend

- [ ] 2.1 Elenco con schede Clienti, Potenziali, Fornitori
- [ ] 2.2 Scheda soggetto: dati, contatti, diario
- [ ] 2.3 Riquadro "Da ricontattare" nella pagina iniziale di Gestione
- [ ] 2.4 Fornitori nella scheda articolo
- [ ] 2.5 Creazione rapida da `app-campo-ricerca`

## 3. Test

- [ ] 3.1 Soggetto insieme cliente e fornitore, presente in entrambi gli elenchi
- [ ] 3.2 Potenziale con solo nome e telefono; passaggio a cliente
- [ ] 3.3 Partita IVA errata, duplicata, estera
- [ ] 3.4 Un solo fornitore preferito per articolo
- [ ] 3.5 Isolamento tra aziende e permessi
- [ ] 3.6 e2e: crea un potenziale, registra una nota, ritrovalo tra i da ricontattare
