# Tasks

## 1. Backend

- [x] 1.1 Entità `ImpostazioniPosta` e `InvioPreventivo` (design D4) con migration EF Core e relativo test (unicità per azienda, check sulla porta); `dotnet test` verde
- [x] 1.2 Cifratura AES-GCM della password con chiave `Posta:ChiaveCifratura` (design D3), con test di andata e ritorno e di chiave mancante
- [x] 1.3 Aggiungere MailKit e un servizio di invio sostituibile nei test (TLS obbligatorio, timeout 30 s, errori tradotti in messaggi leggibili)
- [x] 1.4 Endpoint delle impostazioni di posta e dell'email di prova (design D5), con validazione; `dotnet build` passa
- [x] 1.5 Endpoint di proposta e invio del preventivo, CCN, storico e `invii` nella scheda (design D5); `dotnet build` passa

## 2. Frontend

- [x] 2.1 Sezione "Posta" nelle Impostazioni con valori proposti per Gmail e Microsoft 365, avviso sul limite di 365 ed email di prova; `ng build` passa
- [x] 2.2 Finestra di invio al posto del `mailto:`, elenco degli invii nella scheda e avviso dopo "Invia"; `ng build` passa

## 3. Test

- [x] 3.1 Test API delle impostazioni: password mai restituita, password invariata, cambio server senza password → 400, Ufficio → 403, altra azienda → 404
- [x] 3.2 Test API dell'invio con servizio finto: destinatario, CCN, oggetto accentato, allegato identico a `/pdf`, storico; bozza → 409, non configurata → 409, errore del server → 502 senza storico, altra azienda → 404, Operatore → 403
- [x] 3.3 Test e2e in `preventivi.spec.ts`: su un preventivo inviato "Scrivi email" apre la finestra e l'invio compare nello storico; su una bozza il pulsante non c'è

## 4. Deploy e verifica

- [x] 4.1 Creare il segreto `van-management-chiave-posta` in Secret Manager e aggiungerlo a `--set-secrets` in `.github/workflows/backend.yml`; documentarlo in `docs/setup-firebase-gcp.md`
- [ ] 4.2 In locale, configurare Gmail con una password per le app (la inserisce l'utente), spedire la prova e un preventivo a un proprio indirizzo; verificare PDF e CCN
