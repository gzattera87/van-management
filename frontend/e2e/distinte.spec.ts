import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

/** Backend simulato: un assieme, una batteria e la sua distinta. Gli importi li calcola il "server". */
test("L'Ufficio compone la distinta da tastiera e vede il riepilogo", async ({ page }) => {
  const articolo = {
    id: 1,
    codice: 'IMP',
    descrizione: 'Impianto elettrico base',
    tipo: 'Assieme',
    unitaMisuraId: 2,
    unita: 'pz',
    prezzoListino: 1000,
    aliquotaIvaId: 7,
    attivo: true,
    margine: null,
  };
  const batteria = { ...articolo, id: 2, codice: 'BAT', descrizione: 'Batteria litio', tipo: 'Materiale' };
  let distinta: Record<string, unknown> | null = null;
  const salvate: Record<string, unknown>[] = [];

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
    const pagina = (elementi: unknown[]) => r.fulfill({ json: { elementi, totale: elementi.length } });
    if (percorso === 'articoli/1') return r.fulfill({ json: articolo });
    if (percorso === 'articoli/cerca') return r.fulfill({ json: [batteria] });
    if (percorso === 'categorie-articolo' || percorso === 'articoli/1/fornitori') return r.fulfill({ json: [] });
    if (percorso === 'articoli/1/usato-in' || percorso === 'soggetti/da-ricontattare') return r.fulfill({ json: [] });
    if (percorso === 'unita-misura' || percorso === 'aliquote-iva') return pagina([]);
    if (percorso === 'tipi-lavorazione') return pagina([{ id: 5, nome: 'Impianto elettrico', attivo: true }]);
    if (percorso === 'articoli/1/distinte') {
      if (req.method() === 'GET') return r.fulfill({ json: distinta ? [distinta] : [] });
      distinta = { id: 9, articoloId: 1, versione: 1, stato: 'Bozza', revisione: 1, righe: [], fasi: [] };
      return r.fulfill({ status: 201, json: distinta });
    }
    if (percorso === 'distinte/9' && req.method() === 'PUT') {
      const corpo = req.postDataJSON() as { righe: object[]; fasi: object[] };
      salvate.push(corpo);
      const righe = corpo.righe.map((x) => ({ ...x, codice: 'BAT', descrizione: 'Batteria litio', unita: 'pz' }));
      distinta = { ...distinta, ...corpo, righe, revisione: 2 };
      return r.fulfill({ json: distinta });
    }
    if (percorso === 'distinte/9/calcolo')
      return r.fulfill({
        json: {
          costo: 701.2,
          prezzoSuggerito: 1061.5,
          minuti: 180,
          pesoKg: 12,
          prezzoListino: 1000,
          differenza: 61.5,
          senzaCosto: [],
          senzaPeso: [],
        },
      });
    return r.fulfill({ status: 404 });
  });

  await page.goto('/gestione/articoli/1');
  await page.getByTestId('distinta-nuova').click();

  // Materiale: ricerca, Invio, quantità.
  const ricerca = page.getByTestId('campo-materiale').locator('input');
  await ricerca.fill('bat');
  await expect(page.getByTestId('voce')).toHaveCount(1);
  await ricerca.press('ArrowDown');
  await ricerca.press('Enter');
  const quantita = page.getByLabel('Quantità di BAT');
  await expect(quantita).toBeFocused();
  await quantita.fill('2');
  await quantita.press('Enter');
  await expect(ricerca).toBeFocused();

  // Fase: la lavorazione riceve il cursore.
  await page.getByTestId('fase-nuova').click();
  await expect(page.getByLabel('Lavorazione')).toBeFocused();
  await page.getByLabel('Minuti').fill('180');
  await page.getByTestId('distinta-salva').click();

  await expect(page.getByTestId('costo')).toContainText('701,20');
  await expect(page.getByTestId('prezzo-suggerito')).toContainText('1061,50');
  await expect(page.getByTestId('differenza-listino')).toContainText('61,50');
  expect(salvate).toHaveLength(1);
  expect(salvate[0]).toMatchObject({
    revisione: 1,
    righe: [{ articoloId: 2, quantita: 2, scartoPercento: 0 }],
    fasi: [{ tipoLavorazioneId: 5, minuti: 180 }],
  });
});
