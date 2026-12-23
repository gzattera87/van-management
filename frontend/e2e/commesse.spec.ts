import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const fase = (stato: string) => ({
  id: 31,
  tipoLavorazioneId: 2,
  descrizione: 'Impianto elettrico',
  minutiPrevisti: 120,
  costoOrarioPreventivato: 30,
  ordine: 0,
  stato,
  fattaIl: stato === 'Fatta' ? '2027-03-05T10:00:00Z' : null,
  fattaDa: stato === 'Fatta' ? 'Rossi Luca' : null,
});

const commessa = {
  id: 5,
  anno: 2027,
  numero: 1,
  tipo: 'Allestimento',
  stato: 'DaIniziare',
  soggettoId: 1,
  soggetto: 'Riva Marco',
  veicoloId: null,
  veicolo: null,
  preventivoId: 9,
  preventivo: '12/2027',
  titolo: 'Allestimento camper',
  arrivoPrevisto: null,
  consegnaPrevista: null,
  arrivatoIl: null,
  consegnatoIl: null,
  kmArrivo: null,
  noteInterne: null,
  noteOfficina: 'Attenzione ai cavi',
  motivoAnnullo: null,
  costoPreventivato: 100,
  ricavoPrevisto: 400,
  costoBudget: 100,
  margine: 300,
  costoParziale: false,
  vociSenzaCosto: [],
  totaleAcconti: 0,
  saldo: 400,
  confermaArchiviata: false,
  xmin: 1,
  voci: [],
  fasi: [fase('DaFare')],
  acconti: [],
  varianti: [],
};

const preventivoAccettato = {
  id: 9,
  anno: 2027,
  numero: 12,
  revisione: 0,
  stato: 'Accettato',
  scaduto: false,
  rapido: false,
  soggettoId: 1,
  soggetto: 'Riva Marco',
  soggettoEmail: null,
  veicoloId: null,
  veicolo: null,
  oggetto: 'Allestimento camper',
  data: '2027-03-01',
  validoFino: '2027-03-31',
  scontoPercento: 0,
  condizioniPagamento: null,
  note: null,
  noteInterne: null,
  imponibile: 400,
  iva: 88,
  totale: 488,
  costoTotale: 100,
  margine: 300,
  costoParziale: false,
  riepilogo: [],
  inviatoIl: '2027-03-02',
  decisoIl: '2027-03-03',
  motivoRifiuto: null,
  commessaId: null,
  commessa: null,
  xmin: 1,
  sezioni: [],
  revisioni: [{ id: 9, revisione: 0, stato: 'Accettato' }],
};

async function accedi(page: Page, ruolo: 'Ufficio' | 'Operatore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo, registraOre: true }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
}

test('Da un preventivo accettato si apre la commessa', async ({ page }) => {
  let richiesta: unknown = null;
  await accedi(page, 'Ufficio');
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/gestione/', '');
    if (percorso === 'preventivi/9') return r.fulfill({ json: preventivoAccettato });
    if (percorso === 'commesse' && req.method() === 'POST') {
      richiesta = req.postDataJSON();
      return r.fulfill({ status: 201, json: commessa });
    }
    if (percorso === 'commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'commesse/5/ore') return r.fulfill({ json: { minuti: 0, fasi: [], persone: [], righe: [] } });
    if (percorso === 'soggetti/1/veicoli') return r.fulfill({ json: [] });
    if (percorso === 'tipi-lavorazione' || percorso === 'aliquote-iva') {
      return r.fulfill({ json: { elementi: [], totale: 0 } });
    }
    // Le altre sezioni della scheda non interessano: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });

  await page.goto('/gestione/preventivi/9');
  await page.getByTestId('apri-commessa').click();
  await expect(page).toHaveURL(/\/gestione\/commesse\/5$/);
  await expect(page.getByTestId('titolo').filter({ hasText: 'Allestimento 1/2027' })).toBeVisible();
  expect(richiesta).toEqual({ tipo: 'Allestimento', preventivoId: 9 });
});

test('In Officina l’operatore segna una fase come fatta, senza vedere importi', async ({ page }) => {
  let stato = 'DaFare';
  await accedi(page, 'Operatore');
  await page.route('**/api/v1/aziende/1/commesse**', (r) => {
    const req = r.request();
    const { fasi: _fasi, costoPreventivato: _c, ricavoPrevisto: _r, ...base } = commessa;
    const lavoro = { ...base, stato: 'InLavorazione', fasiFatte: stato === 'Fatta' ? 1 : 0, fasiTotali: 1 };
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/commesse', '');
    if (percorso === '') return r.fulfill({ json: [lavoro] });
    if (percorso === '/5/fasi/31/stato') {
      stato = (req.postDataJSON() as { stato: string }).stato;
    }
    if (percorso.startsWith('/5/foto') || percorso === '/5/materiali') return r.fulfill({ json: [] });
    if (percorso === '/5' || percorso === '/5/fasi/31/stato') {
      return r.fulfill({ json: { ...lavoro, fasi: [fase(stato)] } });
    }
    return r.fulfill({ status: 404 });
  });

  await page.goto('/officina/lavori');
  await expect(page.getByTestId('lavoro')).toContainText('Allestimento camper');
  await page.getByTestId('lavoro').click();
  await expect(page).toHaveURL(/\/officina\/lavori\/5$/);
  await expect(page.getByTestId('note-officina')).toContainText('Attenzione ai cavi');
  await page.getByTestId('fase-Fatta').click();
  await expect(page.getByTestId('fase')).toHaveAttribute('data-stato', 'Fatta');
  await expect(page.locator('body')).not.toContainText('€');
});
