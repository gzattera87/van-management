## ADDED Requirements

### Requirement: XML accettati dal portale
Prima di emettere fatture reali, almeno tre XML prodotti dall'app (privato, azienda con IVA, uno con acconto o nota di credito) SHALL superare lo strumento di verifica del portale Fatture e Corrispettivi.

#### Scenario: XML di prova verificati
- **WHEN** i tre XML di prova sono controllati con lo strumento del portale
- **THEN** nessuno riporta errori bloccanti

### Requirement: Approvazione del commercialista
Nature IVA, bollo, scomputo degli acconti e termini di pagamento SHALL essere approvati dal commercialista, con la data annotata.

#### Scenario: Approvazione registrata
- **WHEN** il commercialista conferma le regole usate dall'app
- **THEN** la data di approvazione è annotata nei task del change

### Requirement: Dati di partenza e uscita da Odoo
Prima della disdetta di Odoo, l'ultimo numero fattura e il formato della numerazione SHALL essere impostati nell'app, le fatture esportate in XML e PDF e la conservazione dell'Agenzia delle Entrate attivata.

#### Scenario: Passaggio da Odoo
- **WHEN** la numerazione è impostata, le fatture di Odoo sono esportate e la conservazione è attiva
- **THEN** Odoo si può disdire senza perdere lo storico né la continuità dei numeri
