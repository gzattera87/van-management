import { expect, test, type Page } from '@playwright/test';

const commesse = {
  passoMinuti: 15,
  commesse: [
    {
      id: 7,
      anno: 2027,
      numero: 7,
      titolo: 'Camper Rossi',
      cliente: 'Riva Marco',
      veicolo: null,
      stato: 'InLavorazione',
      fasi: [{ id: 31, descrizione: 'Impianto elettrico', stato: 'DaFare' }],
    },
  ],
};

interface Corpo {
  data: string;
  commessaId: number | null;
  faseId: number | null;
  minuti: number;
  chiaveClient: string;
}

/** Operatore con l'API simulata: `rete.assente` fa fallire le scritture come se mancasse il segnale. */
async function preparaOfficina(page: Page) {
  const rete = { assente: false };
  const tentativi: Corpo[] = [];
  const inviate: Record<string, unknown>[] = [];
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Operatore', registraOre: true }],
      },
    }),
  );
  await page.route('**/health', (r) => (rete.assente ? r.abort('failed') : r.fulfill({ json: { stato: 'ok' } })));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
    if (rete.assente) return r.abort('failed');
    if (percorso === 'ore/commesse') return r.fulfill({ json: commesse });
    if (percorso === 'ore' && req.method() === 'GET') return r.fulfill({ json: inviate });
    if (percorso === 'ore' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Corpo;
      inviate.push({
        id: inviate.length + 1,
        dipendenteId: 10,
        dipendenteNome: 'Luca Verdi',
        data: corpo.data,
        commessaId: 7,
        commessaAnno: 2027,
        commessaNumero: 7,
        commessaTitolo: 'Camper Rossi',
        faseId: corpo.faseId,
        faseDescrizione: 'Impianto elettrico',
        tipoLavorazioneId: null,
        tipoLavorazioneNome: null,
        minuti: corpo.minuti,
        note: null,
        chiaveClient: corpo.chiaveClient,
        avvisi: [],
      });
      return r.fulfill({ status: 201, json: inviate[inviate.length - 1] });
    }
    return r.fulfill({ status: 404 });
  });
  page.on('request', (req) => {
    if (req.method() === 'POST' && req.url().endsWith('/api/v1/aziende/1/ore')) tentativi.push(req.postDataJSON() as Corpo);
  });
  return { rete, tentativi, inviate };
}

async function registraDueOre(page: Page) {
  await page.getByTestId('registra').click();
  await page.getByTestId('campo-commessa').selectOption({ index: 1 });
  await page.getByTestId('campo-fase').selectOption({ index: 1 });
  await page.getByTestId('durata-120').click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
}

test('Senza rete la registrazione resta in coda e parte da sola al ritorno del segnale', async ({ page }) => {
  const { rete, tentativi, inviate } = await preparaOfficina(page);
  await page.goto('/officina/oggi');
  await expect(page.getByTestId('nessuna-ora')).toBeVisible();

  rete.assente = true;
  await registraDueOre(page);

  await expect(page.getByTestId('ore-oggi')).toHaveAttribute('data-stato', 'DaInviare');
  await expect(page.getByTestId('totale-oggi')).toContainText('2 h');
  await expect(page.getByTestId('stato-offline')).toContainText('Offline');
  await expect(page.getByTestId('coda-conteggio')).toContainText('1 da inviare');
  expect(inviate).toHaveLength(0);

  // Torna il segnale: l'app verifica la rete e invia la coda.
  rete.assente = false;
  await page.evaluate(() => window.dispatchEvent(new Event('online')));

  await expect(page.getByTestId('barra-stato')).toHaveCount(0);
  await expect(page.getByTestId('ore-oggi')).toHaveAttribute('data-stato', 'Inviata');
  await expect(page.getByTestId('ore-oggi')).toHaveCount(1);
  expect(inviate).toHaveLength(1);
  // Il tentativo fallito e quello riuscito hanno la stessa chiave: il server non ne crea due.
  expect(tentativi.length).toBeGreaterThanOrEqual(2);
  expect(new Set(tentativi.map((t) => t.chiaveClient)).size).toBe(1);
  expect(inviate[0]).toMatchObject({ commessaId: 7, faseId: 31, minuti: 120 });
});

test('Uscendo con registrazioni non inviate l’app avvisa che andranno perse', async ({ page }) => {
  const { rete } = await preparaOfficina(page);
  await page.goto('/officina/oggi');
  await expect(page.getByTestId('nessuna-ora')).toBeVisible();
  rete.assente = true;
  await registraDueOre(page);
  await expect(page.getByTestId('coda-conteggio')).toContainText('1 da inviare');

  await page.getByTestId('apri-menu').click();
  await page.getByTestId('menu-esci').click();
  await expect(page.locator('ion-alert')).toContainText('andrà persa');
  await page.getByTestId('uscita-resta').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  await expect(page.getByTestId('coda-conteggio')).toContainText('1 da inviare');

  await page.getByTestId('apri-menu').click();
  await page.getByTestId('menu-esci').click();
  await page.getByTestId('uscita-conferma').click();
  await expect(page).toHaveURL(/\/login$/);
});

test('L’attività interna richiede le note e il modulo non accetta durate vuote', async ({ page }) => {
  await preparaOfficina(page);
  await page.goto('/officina/registra');
  await page.getByTestId('salva').click();
  await expect(page.getByTestId('errore')).toContainText('Scegli la durata');
  await page.getByTestId('durata-60').click();
  await page.getByTestId('salva').click();
  await expect(page.getByTestId('errore')).toContainText('scrivi che cosa hai fatto');
});
