import { type Page, expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

async function accedi(page: Page, percorso = '/gestione') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [
          { id: 1, ragioneSociale: 'Azienda 1', dipendenteId: 10, ruolo: 'Amministratore', registraOre: true, logoVersione: null },
        ],
      },
    }),
  );
  await page.route('**/api/v1/aziende/**', (r) => r.fulfill({ json: [] }));
  await page.goto(percorso);
}

const larghezzaContenuto = (page: Page) =>
  page.locator('#principale').evaluate((e) => e.getBoundingClientRect().width);

test('a 1280 px comprime il menu, il contenuto usa tutta la larghezza e la scelta resta dopo la ricarica', async ({ page }) => {
  await accedi(page);
  await expect(page.getByTestId('menu-inizio')).toBeVisible();
  const stretto = await larghezzaContenuto(page);
  expect(stretto).toBeLessThan(1280);

  await page.getByTestId('comprimi-menu').click();
  await expect(page.getByTestId('menu-inizio')).toBeHidden();
  await expect.poll(() => larghezzaContenuto(page)).toBe(1280);
  // Compresso, il menu si raggiunge a comparsa dalla barra.
  await expect(page.getByTestId('apri-menu')).toBeVisible();

  await page.reload();
  await expect(page.getByRole('button', { name: 'Riapri il menu laterale' })).toBeVisible();
  await expect(page.getByTestId('menu-inizio')).toBeHidden();

  await page.getByTestId('comprimi-menu').click();
  await expect(page.getByTestId('menu-inizio')).toBeVisible();
});

test('a 800 px il pulsante di compressione non c\'è', async ({ page }) => {
  await page.setViewportSize({ width: 800, height: 800 });
  await accedi(page);
  await expect(page.getByTestId('apri-menu')).toBeVisible();
  await expect(page.getByTestId('comprimi-menu')).toBeHidden();
});

test('in Officina il pulsante di compressione non c\'è', async ({ page }) => {
  await accedi(page, '/officina/lavori');
  await expect(page.getByTestId('scheda-lavori')).toBeVisible();
  await expect(page.getByTestId('comprimi-menu')).toHaveCount(0);
});
