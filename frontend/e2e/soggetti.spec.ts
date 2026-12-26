import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

type Soggetto = Record<string, unknown> & { prossimoContatto: string | null };

/** Backend simulato: un solo soggetto con il suo diario. */
test('Si crea un potenziale, si registra una nota e lo si ritrova tra i da ricontattare', async ({ page }) => {
  let soggetto: Soggetto | null = null;
  const note: Record<string, unknown>[] = [];
  const oggi = new Date();
  const data = new Date(oggi.getFullYear(), oggi.getMonth(), oggi.getDate() - 3, 12).toISOString().slice(0, 10);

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
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/gestione/soggetti', '');
    const metodo = req.method();
    if (percorso === '/da-ricontattare') {
      return r.fulfill({
        json: soggetto?.prossimoContatto
          ? [
              {
                id: 1,
                nomeCompleto: 'Riva Marco',
                prossimoContatto: soggetto.prossimoContatto,
                giorniRitardo: 3,
                telefono: '333 1234567',
                email: null,
                ultimaNota: note[0]?.['testo'] ?? null,
              },
            ]
          : [],
      });
    }
    if (percorso === '/simili') return r.fulfill({ json: [] });
    if (percorso === '' && metodo === 'POST') {
      soggetto = { ...(req.postDataJSON() as Soggetto), id: 1, nomeCompleto: 'Riva Marco' };
      return r.fulfill({ status: 201, json: soggetto });
    }
    if (percorso === '') return r.fulfill({ json: { elementi: [], totale: 0 } });
    if (percorso === '/1' && metodo === 'PUT') {
      soggetto = { ...(req.postDataJSON() as Soggetto), id: 1, nomeCompleto: 'Riva Marco' };
      return r.fulfill({ json: soggetto });
    }
    if (percorso === '/1') return r.fulfill({ json: soggetto });
    if (['/1/contatti', '/1/veicoli', '/1/commesse'].includes(percorso)) return r.fulfill({ json: [] });
    if (percorso === '/1/note' && metodo === 'POST') {
      const nota = { id: 1, data: oggi.toISOString(), autore: 'Ufficio Test', ...(req.postDataJSON() as object) };
      note.unshift(nota);
      return r.fulfill({ status: 201, json: nota });
    }
    if (percorso === '/1/note') return r.fulfill({ json: note });
    return r.fulfill({ status: 404 });
  });
  await page.route(/\/gestione\/(condizioni|modalita)-pagamento(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/listini(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/preventivi(\?|$)/, (r) => r.fulfill({ json: [] }));
  await page.route(/\/gestione\/scadenze(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));

  await page.goto('/');
  await expect(page).toHaveURL(/\/gestione$/);
  await expect(page.getByTestId('da-ricontattare')).toContainText('Nessuno da ricontattare');

  await page.getByTestId('menu-soggetti').click();
  await page.getByTestId('scheda-potenziale').click();
  await page.getByTestId('nuovo').click();
  await page.getByTestId('campo-nome').locator('input').fill('Marco');
  await page.getByTestId('campo-cognome').locator('input').fill('Riva');
  await page.getByTestId('campo-telefono').locator('input').fill('333 1234567');
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/gestione\/soggetti\/1$/);
  expect(soggetto).toMatchObject({ statoCliente: 'Potenziale', fornitore: false, telefono: '333 1234567' });
  // La scheda "nuovo" lascia il posto a quella del soggetto creato.
  await expect(page.locator('app-soggetto')).toHaveCount(1);

  await page.getByTestId('nota-testo').locator('textarea').fill('Interessato a un letto a castello');
  await page.getByTestId('prossimo-contatto').locator('input').fill(data);
  await page.getByTestId('nota-salva').click();
  await expect(page.getByTestId('nota')).toContainText('letto a castello');
  await expect.poll(() => soggetto?.prossimoContatto).toBe(data);

  await page.getByTestId('menu-inizio').click();
  await expect(page.getByTestId('da-ricontattare-riga')).toContainText('Riva Marco');
  await expect(page.getByTestId('da-ricontattare-riga')).toContainText('3 giorni di ritardo');
});

test("Fornitore creato dalla scheda articolo, e il costo si aggiorna solo se l'utente accetta", async ({ page }) => {
  const articolo = {
    id: 1,
    codice: 'BAT',
    descrizione: 'Batteria',
    descrizioneEstesa: null,
    tipo: 'Materiale',
    categoriaId: null,
    categoria: null,
    unitaMisuraId: 2,
    unita: 'pz',
    prezzoListino: 100,
    costo: 60,
    margine: 40,
    aliquotaIvaId: 7,
    pesoKg: null,
    codiceBarre: null,
    gestitoAMagazzino: false,
    scortaMinima: null,
    attivo: true,
  };
  const costi: unknown[] = [];
  let collegato: Record<string, unknown> | null = null;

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
    if (percorso === 'articoli/1') {
      if (req.method() === 'PUT') costi.push((req.postDataJSON() as { costo: number }).costo);
      return r.fulfill({ json: articolo });
    }
    if (percorso === 'articoli/1/fornitori') return r.fulfill({ json: [] });
    if (percorso === 'articoli/1/fornitori/5') {
      collegato = req.postDataJSON() as Record<string, unknown>;
      return r.fulfill({ json: [{ ...collegato, soggettoId: 5, fornitore: 'Nord srl', aggiornatoIl: '2026-12-20' }] });
    }
    if (percorso === 'soggetti/simili') return r.fulfill({ json: [] });
    if (percorso === 'soggetti' && req.method() === 'POST') {
      return r.fulfill({
        status: 201,
        json: { ...(req.postDataJSON() as object), id: 5, nomeCompleto: 'Nord srl' },
      });
    }
    if (percorso === 'categorie-articolo') return r.fulfill({ json: [] });
    return r.fulfill({ json: { elementi: [], totale: 0 } });
  });
  await page.route(/\/gestione\/(condizioni|modalita)-pagamento(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/listini(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));

  await page.goto('/gestione/articoli/1');
  await page.getByTestId('fornitore-nuovo').click();
  await page.getByTestId('campo-fornitore').locator('input').fill('Nord srl');
  await page.getByTestId('voce-nuovo').click();
  await expect(page.getByTestId('rapida-denominazione').locator('input')).toHaveValue('Nord srl');
  await page.getByTestId('rapida-salva').click();
  await page.getByTestId('fornitore-prezzo').locator('input').fill('55.5');
  await page.getByTestId('fornitore-salva').click();

  await expect(page.getByTestId('preferito')).toBeVisible();
  expect(collegato).toMatchObject({ prezzo: 55.5, preferito: true });
  expect(costi).toEqual([]);
  await page.getByTestId('conferma').click();
  await expect.poll(() => costi).toEqual([55.5]);
});
