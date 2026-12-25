import { type Page, expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';

async function accedi(page: Page, ruolo: 'Amministratore' | 'Ufficio') {
  const confermati: unknown[] = [];
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [
          { id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo, registraOre: false, logoVersione: null },
        ],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', async (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/gestione/', '');
    if (percorso === 'importazioni/categorie/modello')
      return r.fulfill({
        body: Buffer.from('PK finto'),
        contentType: xlsx,
        headers: { 'Content-Disposition': 'attachment; filename=modello-categorie.xlsx' },
      });
    if (percorso === 'importazioni/categorie/anteprima')
      return r.fulfill({
        json: {
          elementi: [
            {
              righe: [2],
              stato: 'Valido',
              errori: [],
              descrizione: 'Rivestimenti / Pannelli · PANN',
              dati: { riga: 2, categoria: 'Rivestimenti / Pannelli', prefisso: 'PANN' },
            },
          ],
          valide: 1,
          errori: 0,
          giaPresenti: 0,
        },
      });
    if (percorso === 'importazioni/categorie/conferma') {
      confermati.push(...(req.postDataJSON() as { elementi: unknown[] }).elementi);
      return r.fulfill({ json: { creati: 1 } });
    }
    if (percorso === 'categorie-articolo') return r.fulfill({ json: [] });
    return r.fulfill({ json: { elementi: [], totale: 0 } });
  });
  return confermati;
}

test("L'Ufficio importa le categorie da Excel e rivede il prefisso", async ({ page }) => {
  const confermati = await accedi(page, 'Ufficio');
  await page.goto('/gestione/categorie-articolo');
  await page.getByTestId('importa-excel').click();
  await expect(page).toHaveURL(/\/gestione\/importa\/categorie$/);
  await expect(page.getByText('Importa categorie di articolo')).toBeVisible();

  await page.locator('input[type=file]').setInputFiles({
    name: 'categorie.xlsx',
    mimeType: xlsx,
    buffer: Buffer.from('PK finto'),
  });
  await expect(page.getByTestId('nota')).toContainText('prefisso');
  await expect(page.getByText('Rivestimenti / Pannelli · PANN')).toBeVisible();
  await page.getByTestId('importa').click();
  await expect(page.getByTestId('esito')).toContainText('1 categoria importata');
  expect(confermati).toEqual([{ riga: 2, categoria: 'Rivestimenti / Pannelli', prefisso: 'PANN' }]);
});

test("L'Ufficio non vede «Importa da Excel» per tipi di lavorazione e aliquote IVA, né apre le rotte", async ({
  page,
}) => {
  await accedi(page, 'Ufficio');
  for (const percorso of ['/gestione/tipi-lavorazione', '/gestione/aliquote-iva']) {
    await page.goto(percorso);
    await expect(page.locator('app-elenco')).toBeVisible();
    await expect(page.getByTestId('importa-excel')).toHaveCount(0);
  }
  await page.goto('/gestione/importa/tipi-lavorazione');
  await expect(page).toHaveURL(/\/gestione$/);
  await page.goto('/gestione/importa/aliquote-iva');
  await expect(page).toHaveURL(/\/gestione$/);
});

test("L'Amministratore vede «Importa da Excel» per tipi di lavorazione e aliquote IVA", async ({ page }) => {
  await accedi(page, 'Amministratore');
  for (const [percorso, anagrafica] of [
    ['/gestione/tipi-lavorazione', 'tipi-lavorazione'],
    ['/gestione/aliquote-iva', 'aliquote-iva'],
  ]) {
    await page.goto(percorso);
    await page.getByTestId('importa-excel').click();
    await expect(page).toHaveURL(new RegExp(`/gestione/importa/${anagrafica}$`));
  }
});
