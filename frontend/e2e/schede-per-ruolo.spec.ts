import { expect, Page, test } from '@playwright/test';

type Ruolo = 'Amministratore' | 'Operatore';
const azienda = (id: number, ruolo: Ruolo, registraOre = true) =>
  ({ id, ragioneSociale: `Azienda ${id}`, dipendenteId: id * 10, ruolo, registraOre });

/** Simula una sessione attiva e risponde a `/me` con le aziende indicate. */
async function accedi(page: Page, aziende: ReturnType<typeof azienda>[]) {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: { id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false, aziende },
  }));
  await page.goto('/');
}

const schede = (page: Page) =>
  page.locator('[data-testid^="scheda-"]').evaluateAll((els) => els.map((e) => e.getAttribute('data-testid')!.slice(7)));

test('Operatore: solo Oggi e Storico, nessun selettore', async ({ page }) => {
  await accedi(page, [azienda(1, 'Operatore')]);
  await expect(page.getByTestId('scheda-oggi')).toBeVisible();
  expect(await schede(page)).toEqual(['oggi', 'storico']);
  await expect(page.getByTestId('selettore-azienda')).toHaveCount(0);
  await expect(page).toHaveURL(/\/oggi$/);
});

test('Amministratore: tutte le schede', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore')]);
  await expect(page.getByTestId('scheda-oggi')).toBeVisible();
  expect(await schede(page)).toEqual(['oggi', 'storico', 'pianificazione', 'mese', 'dashboard', 'anagrafiche', 'impostazioni']);
});

test('Amministratore che non lavora sul campo: apre Mese, senza Oggi', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore', false)]);
  await expect(page).toHaveURL(/\/mese$/);
  expect(await schede(page)).not.toContain('oggi');
});

test('Operatore su pagina amministrativa torna a Oggi', async ({ page }) => {
  await accedi(page, [azienda(1, 'Operatore')]);
  await page.goto('/anagrafiche');
  await expect(page).toHaveURL(/\/oggi$/);
});

test('Più aziende: selettore visibile e schede secondo il ruolo nell\'azienda scelta', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore'), azienda(2, 'Operatore')]);
  await expect(page.getByTestId('selettore-azienda')).toBeVisible();
  expect(await schede(page)).toHaveLength(7);

  await page.getByTestId('selettore-azienda').click();
  await page.getByRole('radio', { name: 'Azienda 2' }).click();

  await expect.poll(() => schede(page)).toEqual(['oggi', 'storico']);
});

test('Account senza aziende: pagina "non abilitato" ed Esci', async ({ page }) => {
  await accedi(page, []);
  await expect(page.getByTestId('messaggio')).toContainText('non è abilitato');
  await page.getByTestId('esci').click();
  await expect(page).toHaveURL(/\/login$/);
});

test('Link di una notifica: apre la pagina nell\'azienda indicata', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore'), azienda(2, 'Operatore')]);
  await expect(page.getByTestId('selettore-azienda')).toBeVisible();
  await page.goto('/oggi?azienda=2');
  await expect(page).toHaveURL(/\/oggi$/);
  await expect.poll(() => schede(page)).toEqual(['oggi', 'storico']);
});
