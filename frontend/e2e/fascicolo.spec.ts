import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const commessa = {
  id: 5,
  anno: 2027,
  numero: 7,
  tipo: 'Intervento',
  stato: 'InLavorazione',
  soggettoId: 1,
  soggetto: 'Riva Marco',
  veicoloId: null,
  veicolo: null,
  preventivoId: null,
  preventivo: null,
  titolo: 'Allestimento camper',
  arrivoPrevisto: null,
  consegnaPrevista: null,
  arrivatoIl: null,
  consegnatoIl: null,
  kmArrivo: null,
  noteInterne: null,
  noteOfficina: null,
  motivoAnnullo: null,
  costoPreventivato: 0,
  ricavoPrevisto: 0,
  costoBudget: 0,
  margine: 0,
  costoParziale: false,
  vociSenzaCosto: [],
  totaleAcconti: 0,
  saldo: 0,
  confermaArchiviata: false,
  xmin: 1,
  voci: [],
  fasi: [],
  acconti: [],
  varianti: [],
};

/** Backend simulato: la commessa senza fascicolo, che si crea e riceve un allegato. */
test('Si crea il fascicolo, si carica un allegato e si scarica lo zip', async ({ page }) => {
  let creato = false;
  let allegato: string | null = null;
  const fascicolo = () => ({
    id: 1,
    commessaId: 5,
    nomeModello: 'Autocaravan (M1)',
    daConfermare: true,
    dataCollaudo: null,
    esito: null,
    protocollo: null,
    riservaKg: null,
    note: null,
    xmin: 1,
    obbligatorie: 1,
    presenti: 0,
    mancanti: ['Relazione tecnica'],
    voci: [
      {
        id: 11,
        titolo: 'Relazione tecnica',
        descrizione: null,
        obbligatoria: true,
        riferimento: null,
        stato: 'DaFare',
        responsabileId: null,
        responsabile: null,
        entroIl: null,
        note: null,
        allegati: allegato
          ? [{ id: 21, fotoId: null, nomeFile: allegato, tipoContenuto: 'application/pdf', byte: 9, url: 'x' }]
          : [],
      },
    ],
  });
  const cors = { 'access-control-allow-origin': '*', 'access-control-expose-headers': 'Content-Disposition' };

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'ufficio@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Ufficio', registraOre: false }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
    const scrittura = req.method() === 'POST';

    if (percorso === 'gestione/commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'gestione/soggetti/1/veicoli' || percorso === 'commesse/5/foto') return r.fulfill({ json: [] });
    if (percorso === 'gestione/dipendenti/nomi') return r.fulfill({ json: [] });
    if (percorso === 'gestione/modelli-fascicolo') {
      return r.fulfill({ json: { elementi: [{ id: 3, nome: 'Autocaravan (M1)' }], totale: 1 } });
    }
    if (percorso === 'gestione/commesse/5/fascicolo') {
      if (scrittura) creato = true;
      return creato ? r.fulfill({ json: fascicolo() }) : r.fulfill({ status: 204 });
    }
    if (percorso === 'gestione/commesse/5/fascicolo/voci/11/allegati' && scrittura) {
      allegato = 'relazione.pdf';
      return r.fulfill({ status: 201, json: fascicolo() });
    }
    if (percorso === 'gestione/commesse/5/fascicolo/zip') {
      return r.fulfill({
        body: 'PK',
        contentType: 'application/zip',
        headers: { ...cors, 'content-disposition': 'attachment; filename="Fascicolo 7-2027.zip"' },
      });
    }
    // Le altre sezioni della pagina non interessano: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });

  await page.goto('/gestione/commesse/5');
  await page.getByTestId('fascicolo-crea').click();
  await expect(page.getByTestId('da-confermare')).toContainText('Elenco da confermare con il tecnico');
  await expect(page.getByTestId('avanzamento')).toContainText('0 su 1');

  await page
    .getByTestId('allegato-file')
    .setInputFiles({ name: 'relazione.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.7\n') });
  await expect(page.getByTestId('allegato')).toContainText('relazione.pdf');

  const scaricamento = page.waitForEvent('download');
  await page.getByTestId('fascicolo-zip').click();
  expect((await scaricamento).suggestedFilename()).toBe('Fascicolo 7-2027.zip');
});
