## Why

È il cuore dell'app: oggi i rapportini sono fogli di carta o messaggi WhatsApp, e
a fine mese il titolare ricostruisce a mano chi è stato da chi, per quanto, con
quali attrezzature, quanti km. Ogni dipendente deve registrare il proprio lavoro
giorno per giorno, e il sistema deve valorizzarlo subito con i prezzi in vigore,
così a fine mese resta solo da verificare.

## What Changes

- **Intervento**: una visita di un dipendente presso un indirizzo di un cliente in
  una data. Contiene:
  - una o più **righe di attività** (tipo di attività + durata in minuti, nota facoltativa);
  - zero o più **utilizzi di attrezzature/materiali** (quantità in ore per quelle a
    costo orario, in unità per quelle a costo unitario);
  - il **mezzo** usato per arrivarci, oppure "nessuno" (passeggero di un collega):
    la trasferta si addebita solo a chi indica il mezzo, così una squadra di tre
    persone sullo stesso furgone genera una sola trasferta;
  - km manuali facoltativi (deviazioni, più giri) e note.
- **Calcolo degli importi lato server** al salvataggio, con i prezzi storicizzati
  sulla riga: manodopera, attrezzature, trasferta (km × costo al km), totale.
- **Permessi**: l'Operatore crea, modifica ed elimina solo i propri interventi, con
  data non futura e in un mese aperto; l'Amministratore lo fa per chiunque.
- **Scheda "Oggi"**: interventi della giornata scelta con totale ore e modulo di
  inserimento. **Scheda "Storico"**: i propri interventi mese per mese con ore per giorno.
- Vista amministrativa degli interventi filtrabile per mese, dipendente e cliente, con importi.
- Le anagrafiche usate negli interventi vengono disattivate invece che cancellate
  (implementazione di `IVerificaUtilizzo`).

## Capabilities

### New Capabilities

- `interventi`: registrazione, permessi, consultazione degli interventi.
- `calcolo-importi`: regole di valorizzazione di manodopera, attrezzature e trasferte.

### Modified Capabilities

Nessuna (si implementano i punti di estensione già previsti).

## Impact

- Migration: tabelle `Intervento`, `RigaAttivita`, `UtilizzoAttrezzatura`.
- Punto di estensione `IStatoPeriodo` (sempre "aperto" finché non arriva `add-chiusura-mensile`).
