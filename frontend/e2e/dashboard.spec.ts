import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000 });

async function accedi(page: Page, ruolo: 'Operatore' | 'Amministratore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'giulio@test.it', nomeVisualizzato: 'Giulio', gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo, registraOre: false }],
    },
  }));
}

const chiave = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;

/** API della dashboard simulata: andamento con un mese per ogni mese dell'intervallo, l'ultimo provvisorio. */
async function simulaDashboard(page: Page) {
  const richieste: string[] = [];
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const url = new URL(r.request().url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    if (!percorso.startsWith('admin/dashboard/')) return r.fulfill({ json: [] });
    richieste.push(percorso + url.search);
    const [da, dm] = url.searchParams.get('dal')!.split('-').map(Number);
    const [aa, am] = url.searchParams.get('al')!.split('-').map(Number);
    const mesi: string[] = [];
    for (let d = new Date(da, dm - 1, 1); d <= new Date(aa, am - 1, 1); d.setMonth(d.getMonth() + 1)) mesi.push(chiave(d));
    switch (percorso.slice('admin/dashboard/'.length)) {
      case 'andamento':
        return r.fulfill({
          json: mesi.map((m, n) => ({ mese: m, imponibile: 100, minuti: 240, provvisorio: n === mesi.length - 1, imponibileAnnoPrima: 80 })),
        });
      case 'clienti':
        return r.fulfill({
          json: [
            { clienteId: 1, nome: 'Giulia Verdi', imponibile: 1200, minuti: 2400, euroOra: 30 },
            { clienteId: 2, nome: 'Bar Centrale', imponibile: 300, minuti: 300, euroOra: 60 },
          ],
        });
      case 'attivita':
        return r.fulfill({ json: [{ tipoAttivitaId: 1, nome: 'Tosatura prato', minuti: 2700, importo: 1440 }] });
      case 'dipendenti':
        return r.fulfill({
          json: [
            { dipendenteId: 10, nome: 'Marco Rossi', minuti: 1872, importoManodopera: 998.4, costoInterno: 624, margine: 374.4 },
            { dipendenteId: 11, nome: 'Luca Bianchi', minuti: 528, importoManodopera: 281.6, costoInterno: null, margine: null },
          ],
        });
      case 'trasferte':
        return r.fulfill({ json: { km: 248.8, importo: 111.96, incidenzaPercentuale: 7.5 } });
      default:
        return r.fulfill({ json: [{ attrezzaturaId: 1, nome: 'Decespugliatore', tipoCosto: 'Orario', quantita: 12.5, importo: 62.5 }] });
    }
  });
  return richieste;
}

test('Amministratore: ultimi 12 mesi con mese corrente provvisorio, KPI, margine parziale e tabelle ordinabili', async ({ page }) => {
  await accedi(page, 'Amministratore');
  const richieste = await simulaDashboard(page);
  await page.goto('/dashboard');

  const oggi = new Date();
  const corrente = chiave(oggi);
  const inizio = chiave(new Date(oggi.getFullYear(), oggi.getMonth() - 11, 1));
  await expect(page.getByTestId('kpi-imponibile')).toHaveText(/1\.?200,00/);
  expect(richieste).toContain(`admin/dashboard/andamento?dal=${inizio}&al=${corrente}`);

  await expect(page.locator('[data-testid^="mese-"][data-provvisorio]')).toHaveCount(12);
  await expect(page.getByTestId(`mese-${corrente}`)).toHaveAttribute('data-provvisorio', 'true');
  await expect(page.getByTestId(`mese-${inizio}`)).toHaveAttribute('data-provvisorio', 'false');

  await expect(page.getByTestId('kpi-euro-ora')).toHaveText(/25,00/);
  await expect(page.getByTestId('copertura-margine')).toHaveText('Margine calcolato sul 78% delle ore');

  // Clienti: ordine del server (imponibile), poi per €/ora decrescente.
  const clienti = page.getByTestId('tabella-clienti').locator('tbody tr td:first-child');
  await expect(clienti).toHaveText(['Giulia Verdi', 'Bar Centrale']);
  await page.getByTestId('tabella-clienti-ordina-euroOra').click();
  await expect(clienti).toHaveText(['Bar Centrale', 'Giulia Verdi']);
  await page.getByTestId('tabella-clienti-ordina-euroOra').click();
  await expect(clienti).toHaveText(['Giulia Verdi', 'Bar Centrale']);

  // Anno scorso: nuova richiesta con l'intervallo gennaio-dicembre.
  await page.getByTestId('intervallo-anno-scorso').click();
  const anno = oggi.getFullYear() - 1;
  await expect.poll(() => richieste).toContain(`admin/dashboard/andamento?dal=${anno}-01&al=${anno}-12`);
});

test('Operatore: la Dashboard non è raggiungibile', async ({ page }) => {
  await accedi(page, 'Operatore');
  await page.route('**/api/v1/aziende/1/**', (r) => r.fulfill({ json: [] }));
  await page.goto('/dashboard');
  await expect(page).not.toHaveURL(/\/dashboard$/);
  await expect(page.getByTestId('scheda-storico')).toBeVisible();
  await expect(page.getByTestId('scheda-gestione')).toHaveCount(0);
});
