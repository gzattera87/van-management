import { expect, test, type Page } from '@playwright/test';

import { autenticatoreVirtuale, senzaAutenticatore } from './autenticatore-virtuale';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const CHIAVE = 'sblocco-biometrico';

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
        aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Ufficio', registraOre: false }],
      },
    }),
  );
  await page.route('**/api/v1/aziende/1/**', (r) => {
    // Categorie e "da ricontattare" sono liste semplici; il resto elenchi paginati.
    const lista = /categorie-articolo|da-ricontattare/.test(r.request().url());
    return r.fulfill({ json: lista ? [] : { elementi: [], totale: 0 } });
  });
}

const blocco = (page: Page) => page.getByTestId('blocco');
const interruttore = (page: Page) => page.getByTestId('menu-sblocco');
const impostazione = (page: Page) => page.evaluate((k) => localStorage.getItem(k), CHIAVE);

async function apriMenu(page: Page) {
  await page.getByTestId('apri-menu').click();
  await expect(page.getByTestId('menu-esci')).toBeVisible();
}

/** Apre la pagina iniziale, accende l'interruttore dal menu e richiude il menu. */
async function attiva(page: Page) {
  await page.goto('/');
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
  await page.goto('/');
  await apriMenu(page);
  await expect(interruttore(page)).toHaveCount(0);
});

test("attivazione annullata: l'interruttore torna spento", async ({ page }) => {
  await autenticatoreVirtuale(page, { isUserVerified: false });
  await prepara(page);
  await page.goto('/');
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
  await apriMenu(page);
  await page.getByTestId('menu-articoli').click();
  await page.getByTestId('nuovo').click();
  const descrizione = page.getByTestId('campo-descrizione').locator('input');
  await descrizione.fill('ql');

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
  await expect(descrizione).toHaveValue('ql');
});

test('dal blocco si può uscire; il nuovo accesso è libero', async ({ page }) => {
  const autenticatore = await autenticatoreVirtuale(page);
  await page.clock.install();
  await prepara(page);
  await attiva(page);

  await autenticatore.verificaUtente(false);
  await background(page, 10);
  await page.getByTestId('blocco-esci').click();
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
