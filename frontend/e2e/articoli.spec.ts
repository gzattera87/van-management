import { type Page, expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';

interface Categoria {
  id: number;
  nome: string;
  categoriaPadreId: null;
  ordine: number;
  attivo: boolean;
  prefisso: string;
  prefissoModificabile: boolean;
}

/** Backend simulato: tiene in memoria categorie e articoli e assegna i codici come il server. */
async function accedi(page: Page) {
  const categorie: Categoria[] = [];
  const articoli: Record<string, unknown>[] = [];
  const inviati: Record<string, unknown>[] = [];
  const numeri = new Map<number, number>();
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

  function crea(corpo: Record<string, unknown>) {
    const categoria = categorie.find((c) => c.id === corpo['categoriaId'])!;
    const numero = (numeri.get(categoria.id) ?? 0) + 1;
    numeri.set(categoria.id, numero);
    categoria.prefissoModificabile = false;
    // Codice e margine li decide il server.
    const creato = {
      ...corpo,
      id: articoli.length + 1,
      codice: categoria.prefisso + String(numero).padStart(10, '0'),
      categoria: categoria.nome,
      unita: 'pz',
      margine: 31.46,
    };
    articoli.push(creato);
    return creato;
  }

  function creaCategoria(nome: string, prefisso: string) {
    const c: Categoria = {
      id: categorie.length + 1,
      nome,
      categoriaPadreId: null,
      ordine: categorie.length,
      attivo: true,
      prefisso,
      prefissoModificabile: true,
    };
    categorie.push(c);
    return c;
  }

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
    if (percorso === 'soggetti/da-ricontattare' || /^articoli\/\d+\/(fornitori|usato-in)$/.test(percorso))
      return r.fulfill({ json: [] });
    if (percorso === 'categorie-articolo' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as { nome: string; prefisso: string };
      return r.fulfill({ status: 201, json: creaCategoria(corpo.nome, corpo.prefisso) });
    }
    if (percorso === 'categorie-articolo') return r.fulfill({ json: categorie });
    if (percorso === 'unita-misura') return pagina(unita);
    if (percorso === 'aliquote-iva') return pagina(aliquote);
    if (percorso === 'importazioni/articoli/anteprima') {
      const dati = { riga: 2, descrizione: 'Cavo 6 mm', categoria: 'Batterie' };
      const elemento = { righe: [2], stato: 'Valido', errori: [], descrizione: dati.descrizione, dati };
      return r.fulfill({ json: { elementi: [elemento], valide: 1, errori: 0, giaPresenti: 0 } });
    }
    if (percorso === 'importazioni/articoli/conferma') {
      for (const e of (req.postDataJSON() as { elementi: { descrizione: string }[] }).elementi)
        crea({ descrizione: e.descrizione, categoriaId: 1 });
      return r.fulfill({ json: { creati: 1 } });
    }
    if (percorso === 'articoli/simili') {
      const parole = url.searchParams.get('descrizione')!.toLowerCase().split(' ');
      return r.fulfill({
        json: articoli.filter(
          (a) => parole.filter((p) => String(a['descrizione']).toLowerCase().includes(p)).length * 2 >= parole.length,
        ),
      });
    }
    if (percorso === 'articoli' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      inviati.push(corpo);
      return r.fulfill({ status: 201, json: crea(corpo) });
    }
    if (percorso === 'articoli') {
      const q = (url.searchParams.get('q') ?? '').toLowerCase();
      return pagina(articoli.filter((a) => `${a['codice']} ${a['descrizione']}`.toLowerCase().includes(q)));
    }
    const singolo = /^articoli\/(\d+)$/.exec(percorso);
    if (singolo) return r.fulfill({ json: articoli[Number(singolo[1]) - 1] });
    // La pagina iniziale legge fatture, fascicoli e cruscotto: un 404 farebbe ricaricare i permessi e cambiare pagina.
    if (percorso === 'fatture' || percorso.startsWith('fatture/') || percorso === 'fascicoli/incompleti')
      return r.fulfill({ json: [] });
    if (percorso === 'cruscotto') {
      const vuoto = { stati: [], inRitardo: [], consegnate: [], senzaRegistrazioni: [] };
      return r.fulfill({ json: { ...vuoto, minutiPrevisti: 0, minuti: 0, residuo: 0, fatturatoMese: 0 } });
    }
    return r.fulfill({ status: 404 });
  });

  return { inviati, creaCategoria };
}

async function nuovoArticolo(page: Page, descrizione: string) {
  await page.goto('/gestione/articoli/nuovo');
  await page.getByTestId('campo-descrizione').locator('input').fill(descrizione);
  await page.getByTestId('campo-categoria').click();
  await page.getByRole('radio', { name: 'Batterie' }).click();
  await page.getByTestId('campo-prezzo').locator('input').fill('890');
  await page.getByTestId('campo-costo').locator('input').fill('610');
}

test("L'Ufficio crea una categoria con prefisso, due articoli con codici consecutivi e li cerca", async ({ page }) => {
  const { inviati } = await accedi(page);
  await page.goto('/gestione/categorie-articolo');
  await page.getByTestId('campo-nome').locator('input').fill('Batterie');
  await page.getByTestId('campo-prefisso').locator('input').pressSequentially('batt');
  await expect(page.getByTestId('campo-prefisso').locator('input')).toHaveValue('BATT');
  await page.getByTestId('salva').click();
  await expect(page.getByTestId('prefisso')).toHaveText('BATT');

  await nuovoArticolo(page, 'Batteria litio 100 Ah');
  await expect(page.getByTestId('nota-codice')).toBeVisible();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/gestione\/articoli\/1$/);
  // La scheda "nuovo" lascia il posto a quella dell'articolo creato.
  await expect(page.locator('app-articolo')).toHaveCount(1);
  await expect(page.getByTestId('margine')).toContainText('31,46%');
  await expect(page.getByTestId('campo-codice').locator('input')).toHaveValue('BATT0000000001');
  await expect(page.getByTestId('campo-codice').locator('input')).not.toBeEditable();

  // Il secondo somiglia al primo: viene segnalato, ma si salva comunque.
  await nuovoArticolo(page, 'Batteria litio 200 Ah');
  await expect(page.getByTestId('articolo-simile')).toContainText('BATT0000000001');
  await expect(page.getByTestId('articolo-simile').locator('a')).toHaveAttribute('target', '_blank');
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/gestione\/articoli\/2$/);
  await expect(page.locator('app-articolo')).toHaveCount(1);
  await expect(page.getByTestId('campo-codice').locator('input')).toHaveValue('BATT0000000002');

  expect(inviati).toHaveLength(2);
  expect(inviati[0]).toMatchObject({ categoriaId: 1, unitaMisuraId: 2, aliquotaIvaId: 7, prezzoListino: 890 });
  expect(inviati[0]).not.toHaveProperty('codice');

  // Il prefisso usato non si cambia più.
  await page.goto('/gestione/categorie-articolo');
  await page.getByTestId('modifica').click();
  await expect(page.getByTestId('prefisso-bloccato')).toBeVisible();
  await expect(page.getByTestId('campo-prefisso').locator('input')).not.toBeEditable();

  await page.goto('/gestione/articoli');
  const cerca = page.getByTestId('cerca').locator('input');
  await cerca.fill('inesistente');
  await expect(page.getByTestId('nessuno')).toBeVisible();
  await cerca.fill('200');
  await expect(page.getByTestId('riga')).toContainText('BATT0000000002');
});

test("L'Ufficio importa gli articoli: il codice è assegnato alla conferma", async ({ page }) => {
  const { creaCategoria } = await accedi(page);
  creaCategoria('Batterie', 'BATT');
  await page.goto('/gestione/importa/articoli');
  await expect(page.getByTestId('nota')).toContainText('assegnato alla conferma');

  await page
    .locator('input[type=file]')
    .setInputFiles({ name: 'articoli.xlsx', mimeType: xlsx, buffer: Buffer.from('PK finto') });
  await page.getByTestId('importa').click();
  await expect(page.getByTestId('esito')).toContainText('1 articolo importato');
  await page.getByTestId('vai-elenco').click();
  await expect(page.getByTestId('riga')).toContainText('BATT0000000001');
});
