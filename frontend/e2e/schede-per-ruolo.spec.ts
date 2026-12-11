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

/** La scheda evidenziata nella barra è questa, e solo questa. */
async function selezionata(page: Page, scheda: string) {
  await expect(page.getByTestId(`scheda-${scheda}`)).toHaveClass(/tab-selected/);
  await expect(page.locator('ion-tab-button.tab-selected')).toHaveCount(1);
}

test('Amministratore: Oggi, Pianificazione, Gestione e Impostazioni', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore')]);
  await expect(page.getByTestId('scheda-oggi')).toBeVisible();
  expect(await schede(page)).toEqual(['oggi', 'pianificazione', 'gestione', 'impostazioni']);
  await page.getByTestId('scheda-pianificazione').click();
  await expect(page).toHaveURL(/\/pianificazione$/);
  await selezionata(page, 'pianificazione');
});

test('Da Gestione si apre ogni funzione, con Gestione evidenziata, e si torna all\'elenco', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore')]);
  await page.getByTestId('scheda-gestione').click();
  for (const voce of ['storico', 'mese', 'dashboard', 'anagrafiche']) {
    await expect(page).toHaveURL(/\/gestione$/);
    await selezionata(page, 'gestione');
    await page.getByTestId(`gestione-${voce}`).click();
    await expect(page).toHaveURL(new RegExp(`/${voce}$`));
    await selezionata(page, 'gestione');
    await page.getByTestId('scheda-gestione').click();
  }
  await expect(page).toHaveURL(/\/gestione$/);
});

for (const percorso of ['/mese', '/mese/interventi']) {
  test(`URL diretto ${percorso}: Gestione evidenziata e il tocco porta all'elenco`, async ({ page }) => {
    await accedi(page, [azienda(1, 'Amministratore')]);
    await expect(page.getByTestId('scheda-oggi')).toBeVisible();
    await page.goto(percorso);
    await expect(page).toHaveURL(new RegExp(`${percorso}$`));
    await selezionata(page, 'gestione');
    await page.getByTestId('scheda-gestione').click();
    await expect(page).toHaveURL(/\/gestione$/);
    await expect(page.getByTestId('gestione-mese')).toBeVisible();
  });
}

test('Amministratore che non lavora sul campo: apre Mese, senza Oggi, con Gestione evidenziata', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore', false)]);
  await expect(page).toHaveURL(/\/mese$/);
  expect(await schede(page)).toEqual(['pianificazione', 'gestione', 'impostazioni']);
  await selezionata(page, 'gestione');
});

test('Operatore su pagina amministrativa torna a Oggi', async ({ page }) => {
  await accedi(page, [azienda(1, 'Operatore')]);
  for (const percorso of ['/anagrafiche', '/gestione', '/pianificazione']) {
    await page.goto(percorso);
    await expect(page).toHaveURL(/\/oggi$/);
  }
});

test('Operatore: nello Storico resta evidenziata la scheda Storico', async ({ page }) => {
  await accedi(page, [azienda(1, 'Operatore')]);
  await page.getByTestId('scheda-storico').click();
  await expect(page).toHaveURL(/\/storico$/);
  await selezionata(page, 'storico');
});

for (const larghezza of [360, 412]) {
  test(`A ${larghezza} px le schede sono intere, con le etichette per intero`, async ({ page }) => {
    await page.setViewportSize({ width: larghezza, height: 800 });
    await accedi(page, [azienda(1, 'Amministratore')]);
    await expect(page.getByTestId('scheda-impostazioni')).toBeVisible();
    const pulsanti = page.locator('ion-tab-button');
    await expect(pulsanti).toHaveCount(4);
    for (const pulsante of await pulsanti.all()) {
      const riquadro = (await pulsante.boundingBox())!;
      expect(riquadro.x).toBeGreaterThanOrEqual(0);
      expect(riquadro.x + riquadro.width).toBeLessThanOrEqual(larghezza);
      // Troncata se il testo, su una riga sola, è più largo dello spazio che l'etichetta ha nel pulsante.
      const misure = await pulsante.locator('ion-label').evaluate((e) => {
        const testo = document.createRange();
        testo.selectNodeContents(e);
        return { testo: testo.getBoundingClientRect().width, spazio: e.getBoundingClientRect().width, pulsante: e.closest('ion-tab-button')!.getBoundingClientRect().width };
      });
      const nome = await pulsante.innerText();
      expect(misure.testo, nome).toBeLessThanOrEqual(misure.spazio + 0.5);
      expect(misure.spazio, nome).toBeLessThanOrEqual(misure.pulsante);
    }
  });
}

test('Più aziende: selettore visibile e schede secondo il ruolo nell\'azienda scelta', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore'), azienda(2, 'Operatore')]);
  await expect(page.getByTestId('selettore-azienda')).toBeVisible();
  expect(await schede(page)).toHaveLength(4);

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
