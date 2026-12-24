import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

/** Backend simulato: tiene in memoria gli articoli creati e li cerca per codice e descrizione. */
test("L'Ufficio crea un articolo e lo trova dalla ricerca", async ({ page }) => {
  const articoli: Record<string, unknown>[] = [];
  const inviati: Record<string, unknown>[] = [];
  const unita = [{ id: 2, sigla: 'pz', descrizione: 'Pezzi', ordine: 1, decimali: 0, sistema: false, attivo: true }];
  const aliquote = [
    {
      id: 7,
      codice: '22',
      descrizione: 'IVA 22%',
      percentuale: 22,
      natura: null,
      riferimentoNormativo: null,
      predefinita: true,
      attivo: true,
    },
  ];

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
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/gestione/', '');
    const pagina = (elementi: unknown[]) => r.fulfill({ json: { elementi, totale: elementi.length } });
    if (
      percorso === 'soggetti/da-ricontattare' ||
      percorso === 'articoli/1/fornitori' ||
      percorso === 'articoli/1/usato-in'
    )
      return r.fulfill({ json: [] });
    if (percorso === 'categorie-articolo') return r.fulfill({ json: [] });
    if (percorso === 'unita-misura') return pagina(unita);
    if (percorso === 'aliquote-iva') return pagina(aliquote);
    if (percorso === 'articoli' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      inviati.push(corpo);
      // Il margine lo calcola il server.
      const creato = { ...corpo, id: 1, categoria: null, unita: 'pz', margine: 31.46 };
      articoli.push(creato);
      return r.fulfill({ status: 201, json: creato });
    }
    if (percorso === 'articoli') {
      const q = (url.searchParams.get('q') ?? '').toLowerCase();
      return pagina(articoli.filter((a) => `${a['codice']} ${a['descrizione']}`.toLowerCase().includes(q)));
    }
    if (percorso === 'articoli/1') return r.fulfill({ json: articoli[0] });
    // La pagina iniziale legge fatture, fascicoli e cruscotto: un 404 farebbe ricaricare i permessi e cambiare pagina.
    if (percorso === 'fatture' || percorso.startsWith('fatture/') || percorso === 'fascicoli/incompleti')
      return r.fulfill({ json: [] });
    if (percorso === 'cruscotto') {
      const vuoto = { stati: [], inRitardo: [], consegnate: [], senzaRegistrazioni: [] };
      return r.fulfill({ json: { ...vuoto, minutiPrevisti: 0, minuti: 0, residuo: 0, fatturatoMese: 0 } });
    }
    return r.fulfill({ status: 404 });
  });

  await page.goto('/');
  await expect(page).toHaveURL(/\/gestione$/);
  await page.getByTestId('menu-articoli').click();
  await page.getByTestId('nuovo').click();

  await page.getByTestId('campo-codice').locator('input').fill('BAT-LI-100');
  await page.getByTestId('campo-descrizione').locator('input').fill('Batteria litio 100 Ah');
  await page.getByTestId('campo-prezzo').locator('input').fill('890');
  await page.getByTestId('campo-costo').locator('input').fill('610');
  await page.getByTestId('salva').click();

  await expect(page).toHaveURL(/\/gestione\/articoli\/1$/);
  // La scheda "nuovo" lascia il posto a quella dell'articolo creato.
  await expect(page.locator('app-articolo')).toHaveCount(1);
  await expect(page.getByTestId('margine')).toContainText('31,46%');
  expect(inviati).toHaveLength(1);
  expect(inviati[0]).toMatchObject({ unitaMisuraId: 2, aliquotaIvaId: 7, prezzoListino: 890, costo: 610 });

  await page.goto('/gestione/articoli');
  const cerca = page.getByTestId('cerca').locator('input');
  await cerca.fill('inesistente');
  await expect(page.getByTestId('nessuno')).toBeVisible();
  await cerca.fill('litio');
  await expect(page.getByTestId('riga')).toContainText('BAT-LI-100');
});
