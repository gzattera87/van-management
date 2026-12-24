import { expect, test, type Page } from '@playwright/test';

interface Inviato {
  dipendenteId: number;
  tipo: string;
  netto: number | null;
  lordo: number | null;
  costoAzienda: number | null;
  pagatoIl: string | null;
}

/** Amministratore con l'API simulata. */
async function prepara(page: Page) {
  const salvati: Inviato[] = [];
  const pagati: { ids: number[]; data: string }[] = [];
  const decorrenze: { dal: string; costoOrario: number }[] = [];
  const persone = [
    { dipendenteId: 1, nome: 'Anna', cognome: 'Bianchi', attivo: true },
    { dipendenteId: 2, nome: 'Luca', cognome: 'Verdi', attivo: true },
    { dipendenteId: 3, nome: 'Marco', cognome: 'Riva', attivo: true },
  ];
  const tabella = () => ({
    anno: 2027,
    mese: 3,
    righe: persone.map((p) => ({
      ...p,
      compensi: salvati
        .filter((c) => c.dipendenteId === p.dipendenteId)
        .map((c) => ({
          ...c,
          id: 100 + c.dipendenteId,
          pagatoIl: pagati.find((x) => x.ids.includes(100 + c.dipendenteId))?.data ?? null,
          note: null,
          incompleto: c.costoAzienda === null,
        })),
    })),
  });
  await page.setViewportSize({ width: 1366, height: 800 });
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [
          { id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Amministratore', registraOre: false },
        ],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'admin/stipendi') return r.fulfill({ json: tabella() });
    if (percorso.startsWith('admin/stipendi/') && req.method() === 'PUT') {
      salvati.push(...(req.postDataJSON() as { righe: Inviato[] }).righe);
      return r.fulfill({ json: tabella() });
    }
    if (percorso === 'admin/stipendi/paga') {
      pagati.push(req.postDataJSON() as { ids: number[]; data: string });
      return r.fulfill({ status: 204 });
    }
    if (percorso === 'admin/dipendenti/2') {
      return r.fulfill({
        json: {
          id: 2,
          nome: 'Luca',
          cognome: 'Verdi',
          email: 'l@test.it',
          ruolo: 'Operatore',
          registraOre: true,
          attivo: true,
          collegato: true,
          oreGiornata: 8,
        },
      });
    }
    if (percorso === 'admin/dipendenti/2/costi') {
      if (req.method() === 'POST') decorrenze.push(req.postDataJSON() as { dal: string; costoOrario: number });
      return r.fulfill({ json: decorrenze.map((c, i) => ({ id: i + 1, ...c })) });
    }
    if (percorso === 'admin/dipendenti/2/costo-effettivo') {
      return r.fulfill({
        json: {
          mesi: 12,
          costoAzienda: 34800,
          minuti: 104400,
          costoOrario: 20,
          costoInUso: 18,
          propostaDal: '2027-03-01',
        },
      });
    }
    return r.fulfill({ json: [] });
  });
  return { salvati, pagati, decorrenze };
}

test('la griglia si compila da tastiera e si segnano pagate più persone', async ({ page }) => {
  const api = await prepara(page);
  await page.goto('/gestione/stipendi');

  await page.getByLabel('Netto di Bianchi Anna').fill('1500');
  await page.keyboard.press('Enter');
  await expect(page.getByLabel('Netto di Riva Marco')).not.toBeFocused();
  await page.keyboard.type('1600,50');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.type('1700');
  await page.keyboard.press('Control+s');

  await expect(page.getByTestId('stato-compenso').first()).toContainText('Incompleto');
  expect(api.salvati.map((c) => [c.dipendenteId, c.netto])).toEqual([
    [1, 1500],
    [2, 1600.5],
    [3, 1700],
  ]);

  await page.getByLabel('Scegli tutti i compensi da pagare').check();
  await page.getByTestId('data-pagamento').fill('2027-04-10');
  await page.getByTestId('segna-pagati').click();
  await expect(page.getByTestId('stato-compenso').first()).toContainText('Pagato');
  expect(api.pagati).toEqual([{ ids: [101, 102, 103], data: '2027-04-10' }]);
});

test('nella scheda del dipendente si usa il costo effettivo dalla data proposta', async ({ page }) => {
  const api = await prepara(page);
  await page.goto('/gestione/dipendenti/2');

  await expect(page.getByTestId('effettivo')).toContainText('20,00');
  await expect(page.getByTestId('costo-effettivo')).toContainText('18,00');
  await page.getByTestId('usa-costo').click();

  await expect(page.getByTestId('costo')).toContainText('01/03/2027');
  expect(api.decorrenze).toEqual([{ dal: '2027-03-01', costoOrario: 20 }]);
});
