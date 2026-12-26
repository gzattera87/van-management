import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

type Veicolo = Record<string, unknown>;

/** Backend simulato: un cliente, il suo nuovo veicolo e un passaggio di proprietà. */
test('Dalla scheda cliente si crea un veicolo e se ne registra il passaggio di proprietà', async ({ page }) => {
  let inviato: Veicolo | null = null;
  let veicolo: Veicolo | null = null;
  let passaggio: unknown = null;
  const riva = {
    id: 1,
    nomeCompleto: 'Riva Marco',
    forma: 'Privato',
    statoCliente: 'Cliente',
    fornitore: false,
    nome: 'Marco',
    cognome: 'Riva',
    idPaese: 'IT',
    consegnaDiversa: false,
    attivo: true,
  };

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'ufficio@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Ufficio', registraOre: false }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/gestione/', '');
    const metodo = req.method();
    if (percorso === 'scadenze') return r.fulfill({ json: { elementi: [], totale: 0 } });
    if (percorso === 'soggetti/1') return r.fulfill({ json: riva });
    if (percorso === 'soggetti/1/veicoli') return r.fulfill({ json: veicolo ? [veicolo] : [] });
    if (['soggetti/1/note', 'soggetti/1/contatti', 'soggetti/1/commesse', 'veicoli/7/commesse'].includes(percorso))
      return r.fulfill({ json: [] });
    if (percorso === 'soggetti') {
      return r.fulfill({ json: { elementi: [{ id: 2, nomeCompleto: 'Galli Sara' }], totale: 1 } });
    }
    if (percorso === 'veicoli' && metodo === 'POST') {
      inviato = req.postDataJSON() as Veicolo;
      veicolo = {
        ...inviato,
        id: 7,
        targa: 'GH123KL',
        proprietario: 'Riva Marco',
        massaMassimaKg: 3500,
        massaInOrdineDiMarciaKg: 2100,
        portataKg: 1400,
        storico: [{ soggettoId: 1, proprietario: 'Riva Marco', dal: '2026-12-20', al: null }],
      };
      return r.fulfill({ status: 201, json: veicolo });
    }
    if (percorso === 'veicoli/7') return r.fulfill({ json: veicolo });
    if (percorso === 'veicoli/7/passaggio') {
      passaggio = req.postDataJSON();
      veicolo = {
        ...veicolo,
        proprietarioId: 2,
        proprietario: 'Galli Sara',
        storico: [
          { soggettoId: 2, proprietario: 'Galli Sara', dal: '2027-03-10', al: null },
          { soggettoId: 1, proprietario: 'Riva Marco', dal: '2026-12-20', al: '2027-03-10' },
        ],
      };
      return r.fulfill({ json: veicolo });
    }
    return r.fulfill({ status: 404 });
  });
  await page.route(/\/gestione\/(condizioni|modalita)-pagamento(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/listini(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/preventivi(\?|$)/, (r) => r.fulfill({ json: [] }));

  await page.goto('/gestione/soggetti/1');
  await page.getByTestId('veicolo-nuovo').click();
  await page.getByTestId('rapida-targa').locator('input').fill('gh 123 kl');
  await page.getByTestId('rapida-marca').locator('input').fill('Fiat');
  await page.getByTestId('rapida-modello').locator('input').fill('Ducato');
  await page.getByTestId('rapida-veicolo-salva').click();

  await expect(page.getByTestId('veicolo-soggetto')).toContainText('GH123KL');
  expect(inviato).toMatchObject({ proprietarioId: 1, targa: 'gh 123 kl', anno: null, chilometri: null });

  await page.getByTestId('veicolo-soggetto').click();
  await expect(page.getByTestId('portata')).toContainText('1400 kg');
  await page.getByTestId('passaggio-nuovo').click();
  await page.getByTestId('campo-nuovo-proprietario').locator('input').fill('Galli');
  await page.getByTestId('voce').click();
  await page.getByTestId('campo-dal').locator('input').fill('2027-03-10');
  await page.getByTestId('passaggio-salva').click();

  await expect(page.getByTestId('periodo')).toHaveCount(2);
  await expect(page.getByTestId('proprietario')).toHaveText('Galli Sara');
  expect(passaggio).toEqual({ soggettoId: 2, dal: '2027-03-10' });
});

test('Dall’elenco si crea un veicolo scegliendo il proprietario; la targa doppia rimanda all’esistente', async ({
  page,
}) => {
  const esistente = {
    id: 3,
    targa: 'AA000AA',
    telaio: null,
    marca: 'Fiat',
    modello: 'Ducato',
    versione: 'L3H2',
    proprietarioId: 2,
    proprietario: 'Galli Sara',
    attivo: true,
  };
  let inviato: Veicolo | null = null;

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'ufficio@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Ufficio', registraOre: false }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/gestione/', '');
    if (percorso === 'soggetti') {
      return r.fulfill({ json: { elementi: [{ id: 2, nomeCompleto: 'Galli Sara' }], totale: 1 } });
    }
    if (percorso === 'veicoli' && req.method() === 'POST') {
      inviato = req.postDataJSON() as Veicolo;
      return r.fulfill({ status: 409, json: { title: 'Esiste già un veicolo con questa targa', veicoloId: 3 } });
    }
    if (percorso === 'veicoli') return r.fulfill({ json: { elementi: [esistente], totale: 1 } });
    return r.fulfill({ status: 404 });
  });
  await page.route(/\/gestione\/(condizioni|modalita)-pagamento(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/listini(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/preventivi(\?|$)/, (r) => r.fulfill({ json: [] }));

  await page.goto('/gestione/veicoli');
  await expect(page.getByTestId('riga')).toContainText('Fiat Ducato L3H2');
  await expect(page.getByTestId('riga')).toContainText('Galli Sara');
  await page.getByTestId('nuovo').click();
  await page.getByTestId('campo-proprietario').locator('input').fill('Galli');
  await page.getByTestId('voce').click();
  await page.getByTestId('campo-targa').locator('input').fill('AA000AA');
  await page.getByTestId('campo-marca').locator('input').fill('Fiat');
  await page.getByTestId('campo-modello').locator('input').fill('Ducato');
  await page.getByTestId('campo-massa-massima').locator('input').fill('3500');
  await page.getByTestId('salva').click();

  await expect(page.getByTestId('errore')).toContainText('Esiste già un veicolo');
  await expect(page.getByTestId('apri-esistente')).toBeVisible();
  expect(inviato).toMatchObject({ proprietarioId: 2, targa: 'AA000AA', massaMassimaKg: 3500, chilometri: null });
});
