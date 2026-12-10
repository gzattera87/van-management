import { expect, test, type Page } from '@playwright/test';

import { autenticatoreVirtuale, senzaAutenticatore } from './autenticatore-virtuale';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const CHIAVE = 'sblocco-biometrico';

const cataloghi = {
  attivita: [{ id: 1, nome: 'Tosatura prato' }],
  attrezzature: [],
  mezzi: [{ id: 2, nome: 'Furgone Ducato', targa: 'AB123CD' }],
  passoMinuti: 15,
};
const clienti = [
  {
    id: 12,
    nome: 'Giulia Verdi',
    indirizzi: [
      {
        id: 41,
        etichetta: 'Villa',
        indirizzoCompleto: 'Via Roma 12, 20900 Monza (MB)',
        latitudine: null,
        longitudine: null,
        noteAccesso: null,
        predefinito: true,
      },
    ],
  },
];

/**
 * Sessione e API simulate. La sessione si crea solo alla prima apertura della scheda: dopo l'uscita, un
 * ricaricamento non deve rimettere l'utente dentro.
 */
async function prepara(page: Page) {
  await page.addInitScript(() => {
    if (!sessionStorage.getItem('preparata')) {
      sessionStorage.setItem('preparata', '1');
      localStorage.setItem('e2e-utente', '1');
    }
  });
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'luca@test.it',
        nomeVisualizzato: 'Luca',
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Operatore', registraOre: true }],
      },
    }),
  );
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const percorso = new URL(r.request().url()).pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    const periodo = /^periodi\/(\d+)\/(\d+)$/.exec(percorso);
    if (periodo) {
      const [anno, mese] = [Number(periodo[1]), Number(periodo[2])];
      return r.fulfill({ json: { anno, mese, stato: 'Aperto', modificabile: true } });
    }
    if (percorso === 'interventi/suggerimenti') {
      const json = { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null };
      return r.fulfill({ json });
    }
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });
    // L'invio fallisce sempre: gli interventi creati offline restano in coda.
    if (percorso === 'interventi' && r.request().method() === 'POST') return r.fulfill({ status: 500, json: {} });
    if (['interventi', 'proposte', 'assenze'].includes(percorso)) return r.fulfill({ json: [] });
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });
}

const blocco = (page: Page) => page.getByTestId('blocco');
const interruttore = (page: Page) => page.getByTestId('menu-sblocco');
const impostazione = (page: Page) => page.evaluate((k) => localStorage.getItem(k), CHIAVE);

async function apriMenu(page: Page) {
  await page.locator('ion-menu-button').click();
  await expect(page.getByTestId('menu-esci')).toBeVisible();
}

/** Apre Oggi, accende l'interruttore dal menu e richiude il menu. */
async function attiva(page: Page) {
  await page.goto('/oggi');
  await apriMenu(page);
  await interruttore(page).click();
  await expect(page.locator('ion-toast')).toContainText('Sblocco con impronta attivo su questo dispositivo');
  await expect(interruttore(page)).toHaveAttribute('aria-checked', 'true');
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('menu-esci')).toBeHidden();
}

/** Simula l'app che va in background e torna dopo `minuti`. Richiede `page.clock.install()`. */
async function background(page: Page, minuti: number) {
  const visibilita = (stato: string) =>
    page.evaluate((s) => {
      Object.defineProperty(document, 'visibilityState', { value: s, configurable: true });
      document.dispatchEvent(new Event('visibilitychange'));
    }, stato);
  await visibilita('hidden');
  await page.clock.fastForward(minuti * 60_000);
  await visibilita('visible');
}

test("senza autenticatore integrato l'opzione non compare", async ({ page }) => {
  await senzaAutenticatore(page);
  await prepara(page);
  await page.goto('/oggi');
  await apriMenu(page);
  await expect(interruttore(page)).toHaveCount(0);
});

test("attivazione annullata: l'interruttore torna spento", async ({ page }) => {
  await autenticatoreVirtuale(page, { isUserVerified: false });
  await prepara(page);
  await page.goto('/oggi');
  await apriMenu(page);
  await expect(interruttore(page)).toHaveAttribute('aria-checked', 'false');
  await interruttore(page).click();
  await expect(interruttore(page)).toHaveAttribute('aria-checked', 'false');
  expect(await impostazione(page)).toBeNull();
  await page.reload();
  await expect(page.getByTestId('nome-azienda')).toBeVisible();
  await expect(blocco(page)).toHaveCount(0);
});

test('alla riapertura è bloccata, biometria rifiutata e poi sblocco', async ({ page }) => {
  const autenticatore = await autenticatoreVirtuale(page);
  await prepara(page);
  await attiva(page);

  await autenticatore.verificaUtente(false);
  await page.reload();
  await expect(blocco(page)).toBeVisible();
  await expect(page.locator('ion-app')).toHaveAttribute('inert', '');
  await page.getByTestId('blocco-sblocca').click();
  await expect(page.getByTestId('blocco-errore')).toHaveText('Sblocco non riuscito: riprova');

  await autenticatore.verificaUtente(true);
  await page.getByTestId('blocco-sblocca').click();
  await expect(blocco(page)).toHaveCount(0);
  await expect(page.locator('ion-app')).not.toHaveAttribute('inert');
  await expect(page.getByTestId('nome-azienda')).toHaveText('Verde srl');

  // All'apertura la richiesta parte da sola.
  await page.reload();
  await expect(page.getByTestId('nome-azienda')).toBeVisible();
  await expect(blocco(page)).toHaveCount(0);
});

test('background: 2 minuti non bloccano, 10 sì; il modulo resta compilato', async ({ page }) => {
  const autenticatore = await autenticatoreVirtuale(page);
  await page.clock.install();
  await prepara(page);
  await attiva(page);
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();
  await page.getByTestId('cerca-cliente').locator('input').fill('verdi');
  await page.getByTestId('opzione-cliente').click();
  await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi');

  await background(page, 2);
  await expect(blocco(page)).toHaveCount(0);

  await autenticatore.verificaUtente(false);
  await background(page, 10);
  await expect(blocco(page)).toBeVisible();

  // Con Tab non si raggiunge nulla dell'app sotto il blocco.
  for (let i = 0; i < 8; i++) {
    await page.keyboard.press('Tab');
    expect(await page.evaluate(() => !!document.activeElement?.closest('ion-app'))).toBe(false);
  }

  await autenticatore.verificaUtente(true);
  await page.getByTestId('blocco-sblocca').click();
  await expect(blocco(page)).toHaveCount(0);
  await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi');
});

test('dal blocco: uscita con interventi in coda, annullata e poi confermata; nuovo accesso libero', async ({
  page,
  context,
}) => {
  const autenticatore = await autenticatoreVirtuale(page);
  await page.clock.install();
  await prepara(page);
  await attiva(page);

  // Con ng serve non c'è il service worker: il modulo si apre una volta finché c'è rete.
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();
  await expect(page.getByTestId('salva')).toBeVisible();
  await page.goBack();
  await context.setOffline(true);
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();
  await page.getByTestId('cerca-cliente').locator('input').fill('verdi');
  await page.getByTestId('opzione-cliente').click();
  await page.getByTestId('mezzo-2').click();
  await page.getByTestId('salva').click();
  await expect(page.getByTestId('da-inviare')).toContainText('1 intervento da inviare');

  // Anche senza rete si sblocca.
  await background(page, 10);
  await expect(blocco(page)).toHaveCount(0);

  await autenticatore.verificaUtente(false);
  await background(page, 10);
  await page.getByTestId('blocco-esci').click();
  await expect(page.getByTestId('blocco-conferma')).toHaveText('1 intervento non ancora inviato andrà perso');
  await page.getByTestId('blocco-annulla').click();
  await expect(blocco(page)).toBeVisible();
  await expect(page.getByTestId('blocco-sblocca')).toBeVisible();

  await context.setOffline(false);
  await page.getByTestId('blocco-esci').click();
  await page.getByTestId('blocco-esci-comunque').click();
  await expect(page).toHaveURL(/\/login/);
  await expect(blocco(page)).toHaveCount(0);
  expect(await impostazione(page)).toBeNull();

  await page.getByTestId('google').click();
  await expect(page.getByTestId('nome-azienda')).toBeVisible();
  await expect(blocco(page)).toHaveCount(0);
  await apriMenu(page);
  await expect(interruttore(page)).toHaveAttribute('aria-checked', 'false');
});

test('disattivata dal menu: alla riapertura non è bloccata', async ({ page }) => {
  await autenticatoreVirtuale(page);
  await prepara(page);
  await attiva(page);
  await apriMenu(page);
  await interruttore(page).click();
  await expect(interruttore(page)).toHaveAttribute('aria-checked', 'false');
  expect(await impostazione(page)).toBeNull();
  await page.reload();
  await expect(page.getByTestId('nome-azienda')).toBeVisible();
  await expect(blocco(page)).toHaveCount(0);
});
