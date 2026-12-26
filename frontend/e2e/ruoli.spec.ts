import { type Page, expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

type Ruolo = 'Amministratore' | 'Ufficio' | 'Operatore';
const azienda = (id: number, ruolo: Ruolo, registraOre = true) => ({
  id,
  ragioneSociale: `Azienda ${id}`,
  dipendenteId: id * 10,
  ruolo,
  registraOre,
  logoVersione: null,
});

const UNITA = [
  { id: 1, sigla: 'h', descrizione: 'Ore', ordine: 0, decimali: 2, sistema: true, attivo: true },
  { id: 2, sigla: 'pz', descrizione: 'Pezzi', ordine: 1, decimali: 0, sistema: false, attivo: true },
];

/** Simula una sessione attiva; ogni elenco risponde con le unità di prova. */
async function accedi(page: Page, aziende: ReturnType<typeof azienda>[], percorso = '/') {
  const richieste: string[] = [];
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: { id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false, aziende },
    }),
  );
  await page.route('**/api/v1/aziende/**', (r) => {
    const url = new URL(r.request().url());
    richieste.push(url.pathname + url.search);
    const singola = /unita-misura\/(\d+)$/.exec(url.pathname);
    if (singola) return r.fulfill({ json: UNITA[Number(singola[1]) - 1] });
    if (url.pathname.endsWith('/unita-misura')) return r.fulfill({ json: { elementi: UNITA, totale: 120 } });
    if (url.pathname.endsWith('/categorie-articolo')) return r.fulfill({ json: [] });
    if (url.pathname.endsWith('/commesse')) return r.fulfill({ json: [] });
    if (url.pathname.endsWith('/ore')) return r.fulfill({ json: [] });
    if (url.pathname.endsWith('/agenda')) return r.fulfill({ json: [] });
    if (url.pathname.endsWith('/da-ricontattare')) return r.fulfill({ json: [] });
    if (url.pathname.endsWith('/da-caricare')) return r.fulfill({ json: [] });
    return r.fulfill({ json: { elementi: [], totale: 0 } });
  });
  await page.goto(percorso);
  return richieste;
}

// Lo sblocco biometrico dipende dal dispositivo, non dal ruolo.
const vociMenu = (page: Page) =>
  page
    .locator('ion-menu [data-testid^="menu-"]:not([data-testid="menu-sblocco"])')
    .evaluateAll((els) => els.map((e) => e.getAttribute('data-testid')!.slice(5)));

test('Amministratore: apre la pagina iniziale della Gestione, con il menu affiancato', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore')]);
  await expect(page).toHaveURL(/\/gestione$/);
  await expect(page.getByTestId('menu-dipendenti')).toBeVisible();
  expect(await vociMenu(page)).toEqual([
    'inizio',
    'pianificazione',
    'soggetti',
    'veicoli',

    'preventivi',
    'commesse',
    'fatture',
    'scadenzario',
    'risultati',
    'dipendenti',
    'collaboratori',
    'ore',
    'stipendi',
    'articoli',
    'listini',
    'magazzino',
    'acquisti',
    'configurazione',
    'impostazioni',
    'officina',
    'profilo',
    'esci',
  ]);
  await expect(page.getByTestId('apri-menu')).toBeHidden();
});

test('Amministratore che registra ore: passa in Officina e torna', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore')]);
  await page.getByTestId('menu-officina').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  await expect(page.getByTestId('nessuna-ora')).toBeVisible();
  await expect(page.getByTestId('scheda-lavori')).toBeVisible();

  await page.getByTestId('apri-menu').click();
  await page.getByTestId('menu-gestione').click();
  await expect(page).toHaveURL(/\/gestione$/);
  await expect(page.getByTestId('menu-dipendenti')).toBeVisible();
});

test('Amministratore che non registra ore: niente Officina', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore', false)]);
  await expect(page.getByTestId('menu-dipendenti')).toBeVisible();
  expect(await vociMenu(page)).toEqual([
    'inizio',
    'pianificazione',
    'soggetti',
    'veicoli',

    'preventivi',
    'commesse',
    'fatture',
    'scadenzario',
    'risultati',
    'dipendenti',
    'collaboratori',
    'ore',
    'stipendi',
    'articoli',
    'listini',
    'magazzino',
    'acquisti',
    'configurazione',
    'impostazioni',
    'profilo',
    'esci',
  ]);
});

test('Ufficio: Gestione senza Dipendenti né Impostazioni', async ({ page }) => {
  await accedi(page, [azienda(1, 'Ufficio')]);
  await expect(page).toHaveURL(/\/gestione$/);
  await expect(page.getByTestId('menu-articoli')).toBeVisible();
  expect(await vociMenu(page)).toEqual([
    'inizio',
    'pianificazione',
    'soggetti',
    'veicoli',
    'preventivi',
    'commesse',
    'fatture',
    'scadenzario',
    'articoli',
    'listini',
    'magazzino',
    'acquisti',
    'configurazione',
    'profilo',
    'esci',
  ]);
  for (const percorso of ['/gestione/dipendenti', '/gestione/impostazioni', '/officina']) {
    await page.goto(percorso);
    await expect(page).toHaveURL(/\/gestione$/);
  }
});

test('Operatore: apre l’Officina, senza menu di Gestione, e non entra in Gestione dai link', async ({ page }) => {
  await accedi(page, [azienda(1, 'Operatore')]);
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  await expect(page.getByTestId('nessuna-ora')).toBeVisible();
  // Anche su uno schermo largo il menu resta chiuso.
  await expect(page.getByTestId('apri-menu')).toBeVisible();
  await page.getByTestId('apri-menu').click();
  await expect(page.getByTestId('menu-esci')).toBeVisible();
  expect(await vociMenu(page)).toEqual(['profilo', 'esci']);
  for (const percorso of ['/gestione', '/gestione/dipendenti', '/gestione/unita-misura']) {
    await page.goto(percorso);
    await expect(page).toHaveURL(/\/officina\/oggi$/);
  }
});

test('Più aziende: cambiando azienda si va alla pagina iniziale del nuovo ruolo', async ({ page }) => {
  await accedi(page, [azienda(1, 'Amministratore'), azienda(2, 'Operatore')]);
  await page.getByTestId('selettore-azienda').click();
  await page.getByRole('radio', { name: 'Azienda 2' }).click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
});

test('Account senza aziende: pagina "non abilitato" ed Esci', async ({ page }) => {
  await accedi(page, []);
  await expect(page.getByTestId('messaggio')).toContainText('non è abilitato');
  await page.getByTestId('esci').click();
  await expect(page).toHaveURL(/\/login$/);
});

test('Elenco: tornando dalla scheda si ritrovano ricerca, ordine e pagina', async ({ page }) => {
  const richieste = await accedi(page, [azienda(1, 'Ufficio')], '/gestione/unita-misura');
  const cerca = page.getByTestId('cerca').locator('input');
  await cerca.fill('pe');
  await expect(page).toHaveURL(/q=pe/);
  await page.getByTestId('ordina-sigla').click();
  await expect(page).toHaveURL(/ordina=sigla/);
  await page.getByTestId('pagina-successiva').click();
  await expect(page).toHaveURL(/pagina=2/);

  await page.getByRole('link', { name: 'pz' }).click();
  await expect(page).toHaveURL(/\/gestione\/unita-misura\/2$/);
  await expect(page.getByTestId('campo-sigla').locator('input')).toHaveValue('pz');
  await page.goBack();

  await expect(page).toHaveURL(/unita-misura\?q=pe&ordina=sigla&pagina=2$/);
  await expect(cerca).toHaveValue('pe');
  await expect.poll(() => richieste.at(-1)).toContain('q=pe&ordina=sigla');
});

test('Elenco da tastiera: si ordina e si apre un elemento senza mouse', async ({ page }) => {
  await accedi(page, [azienda(1, 'Ufficio')], '/gestione/unita-misura');
  await page.getByTestId('ordina-sigla').focus();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/ordina=sigla$/);
  // Tab fino al collegamento della prima riga, poi Invio.
  for (let i = 0; i < 10; i++) {
    await page.keyboard.press('Tab');
    if (await page.evaluate(() => document.activeElement?.tagName === 'A')) break;
  }
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/gestione\/unita-misura\/1$/);
});

test('A 360 px l’elenco è fatto di schede, senza scorrimento orizzontale', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await accedi(page, [azienda(1, 'Ufficio')], '/gestione/unita-misura');
  await expect(page.locator('li[data-testid="riga"]')).toHaveCount(2);
  await expect(page.locator('app-elenco table')).toHaveCount(0);
  const larghezze = await page.locator('app-unita-misura ion-content').evaluate(async (c) => {
    const s = await (c as HTMLElement & { getScrollElement(): Promise<HTMLElement> }).getScrollElement();
    return [s.scrollWidth, s.clientWidth];
  });
  expect(larghezze[0]).toBeLessThanOrEqual(larghezze[1]);
});

test('Unità di misura: «Indietro» riporta alla Configurazione, anche da apertura diretta', async ({ page }) => {
  await accedi(page, [azienda(1, 'Ufficio')], '/gestione/unita-misura');
  await page.locator('app-unita-misura ion-back-button').click();
  await expect(page).toHaveURL(/\/gestione\/configurazione$/);

  await page.getByTestId('menu-configurazione').click();
  await page.goto('/gestione/unita-misura');
  await expect(page.locator('app-unita-misura ion-back-button')).toBeVisible();
});
