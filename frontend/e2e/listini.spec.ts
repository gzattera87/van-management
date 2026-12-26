import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const BASE = 80;
const articolo = { id: 5, codice: 'POMPA', descrizione: 'Pompa acqua', prezzoListino: BASE };
const aliquote = [{ id: 1, codice: '22', descrizione: 'IVA 22%', percentuale: 22, predefinita: true, attivo: true }];

interface Inviato {
  listinoId: number | null;
  sezioni?: { righe: { articoloId: number | null; prezzoUnitario: number | null }[] }[];
  righe?: { articoloId: number | null; prezzoUnitario: number | null }[];
}

/** Backend simulato: tiene il listino, il suo prezzo, il listino del cliente e i documenti creati. */
async function simula(page: Page, inviati: Record<string, Inviato>) {
  let listino: { id: number; nome: string; descrizione: null; attivo: boolean; xmin: number } | null = null;
  let prezzo: number | null = null;
  let listinoCliente: number | null = null;
  let righe: unknown[] = [];

  const prezzoPer = (listinoId: number | null) => (listinoId !== null && prezzo !== null ? prezzo : BASE);
  const riga = () => ({
    articoloId: 5,
    codice: 'POMPA',
    descrizione: articolo.descrizione,
    prezzo,
    prezzoBase: BASE,
    unita: 'pz',
    costo: 50,
    margine: 40,
  });
  const cliente = () => ({
    id: 1,
    nomeCompleto: 'Camper Sud srl',
    forma: 'Azienda',
    denominazione: 'Camper Sud srl',
    statoCliente: 'Cliente',
    fornitore: false,
    idPaese: 'IT',
    consegnaDiversa: false,
    attivo: true,
    listinoId: listinoCliente,
  });
  const preventivo = () => ({
    id: 9,
    anno: 2027,
    numero: 12,
    revisione: 0,
    stato: 'Bozza',
    scaduto: false,
    rapido: true,
    soggettoId: 1,
    soggetto: 'Camper Sud srl',
    veicoloId: null,
    oggetto: 'Pompa',
    data: '2027-03-01',
    validoFino: '2027-03-31',
    scontoPercento: 0,
    imponibile: 0,
    iva: 0,
    totale: 0,
    costoTotale: 0,
    margine: 0,
    riepilogo: [],
    revisioni: [],
    xmin: 1,
    listinoId: 1,
    listino: 'Rivenditori',
    sezioni: righe.length ? [{ id: 100, titolo: null, facoltativa: false, selezionata: false, importo: 0, righe }] : [],
  });
  const commessa = {
    id: 5,
    anno: 2027,
    numero: 1,
    tipo: 'Allestimento',
    stato: 'Completata',
    soggettoId: 1,
    soggetto: 'Camper Sud srl',
    preventivoId: 9,
    preventivo: '12/2027',
    titolo: 'Pompa',
    costoPreventivato: 50,
    ricavoPrevisto: 70,
    costoBudget: 50,
    margine: 20,
    costoParziale: false,
    vociSenzaCosto: [],
    voci: [],
    fasi: [],
    acconti: [],
    varianti: [],
    xmin: 1,
    listinoId: 1,
    listino: 'Rivenditori',
    listinoModificabile: false,
  };
  const saldo = {
    id: 20,
    tipo: 'Saldo',
    stato: 'Bozza',
    data: '2027-03-10',
    soggettoId: 1,
    nomeCliente: 'Camper Sud srl',
    commessaId: 5,
    commessa: '1/2027',
    modalitaPagamento: 'MP05',
    condizionePagamentoId: null,
    modalitaPagamentoId: null,
    bolloVirtuale: false,
    imponibile: 70,
    iva: 15.4,
    totale: 85.4,
    riepilogo: [],
    scadenze: [],
    scadenzeProposte: [],
    noteCredito: [],
    acconti: [],
    modificabile: true,
    righeModificabili: false,
    listinoId: 1,
    listino: 'Rivenditori',
    listinoModificabile: false,
    righe: [
      {
        id: 1,
        tipo: 'Normale',
        descrizione: articolo.descrizione,
        unitaMisura: 'pz',
        quantita: 1,
        prezzoUnitario: 70,
        scontoPercento: 0,
        percentualeIva: 22,
        importo: 70,
        articoloId: 5,
      },
    ],
    xmin: 1,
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
    const metodo = req.method();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/gestione/', '');
    const listinoChiesto = url.searchParams.has('listinoId') ? Number(url.searchParams.get('listinoId')) : null;
    const pagina = (elementi: unknown[]) => r.fulfill({ json: { elementi, totale: elementi.length } });

    if (percorso === 'listini' && metodo === 'POST') {
      listino = { id: 1, nome: 'Rivenditori', descrizione: null, attivo: true, xmin: 1 };
      return r.fulfill({ status: 201, json: listino });
    }
    if (percorso === 'listini') return pagina(listino ? [{ ...listino, numeroPrezzi: 1 }] : []);
    if (percorso === 'listini/1') return r.fulfill({ json: listino });
    if (percorso === 'listini/1/prezzi') return pagina([riga()]);
    if (percorso === 'listini/1/prezzi/5' && metodo === 'PUT') {
      prezzo = (req.postDataJSON() as { prezzo: number }).prezzo;
      return r.fulfill({ json: riga() });
    }
    if (percorso === 'categorie-articolo') return r.fulfill({ json: [] });
    if (percorso === 'soggetti') return pagina(url.searchParams.get('ruolo') === 'cliente' ? [cliente()] : []);
    if (percorso === 'soggetti/1') {
      if (metodo === 'PUT') listinoCliente = (req.postDataJSON() as Inviato).listinoId;
      return r.fulfill({ json: cliente() });
    }
    if (percorso === 'soggetti/1/veicoli') return r.fulfill({ json: [] });
    if (percorso === 'tipi-lavorazione') return pagina([]);
    if (percorso === 'aliquote-iva') return pagina(aliquote);
    if (percorso === 'articoli/cerca') {
      return r.fulfill({ json: [{ ...articolo, prezzo: prezzoPer(listinoChiesto) }] });
    }
    if (percorso === 'preventivi/riga') {
      return r.fulfill({
        json: {
          tipo: 'Articolo',
          articoloId: 5,
          codice: 'POMPA',
          descrizione: articolo.descrizione,
          unitaMisura: 'pz',
          prezzoUnitario: prezzoPer(listinoChiesto),
          costoUnitario: 50,
          aliquotaIvaId: 1,
          percentualeIva: 22,
        },
      });
    }
    if (percorso === 'preventivi' && metodo === 'POST') {
      inviati['preventivo'] = req.postDataJSON() as Inviato;
      return r.fulfill({ status: 201, json: preventivo() });
    }
    if (percorso === 'preventivi/9') {
      if (metodo === 'PUT') {
        const corpo = req.postDataJSON() as Inviato;
        inviati['righe'] = corpo;
        righe = corpo.sezioni![0].righe.map((x, i) => ({ ...x, id: 1000 + i, importo: x.prezzoUnitario }));
      }
      return r.fulfill({ json: preventivo() });
    }
    if (percorso === 'commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'commesse/5/fatturazione') {
      return r.fulfill({
        json: {
          imponibile: 70,
          fatturato: 0,
          residuo: 70,
          residuoPerAliquota: [],
          rate: [],
          fatture: [],
          puoiFatturare: true,
          motivo: null,
        },
      });
    }
    if (percorso === 'commesse/5/fatture/saldo') return r.fulfill({ status: 201, json: saldo });
    if (percorso === 'fatture/20') return r.fulfill({ json: saldo });
    if (percorso === 'fatture' && metodo === 'POST') {
      inviati['fattura'] = req.postDataJSON() as Inviato;
      return r.fulfill({ status: 201, json: { ...saldo, id: 21 } });
    }
    // Il resto non interessa: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });
}

const listinoScelto = (page: Page) => page.getByTestId('campo-listino').locator('option:checked');

test('Listino, cliente, preventivo, commessa e saldo con gli stessi prezzi; fattura libera con cambio', async ({
  page,
}) => {
  const inviati: Record<string, Inviato> = {};
  await simula(page, inviati);

  await page.goto('/gestione/listini/nuovo');
  await page.getByTestId('campo-nome').fill('Rivenditori');
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/gestione\/listini\/1$/);
  const campoPrezzo = page.getByTestId('prezzo');
  await campoPrezzo.fill('70');
  await campoPrezzo.press('Tab');
  await expect(campoPrezzo).toHaveValue('70');

  await page.goto('/gestione/soggetti/1');
  await page.getByTestId('campo-listino').selectOption({ label: 'Rivenditori' });
  await page.getByTestId('salva').click();
  await expect(listinoScelto(page)).toHaveText('Rivenditori');

  await page.goto('/gestione/preventivi/nuovo?rapido=1&soggettoId=1');
  await expect(listinoScelto(page)).toHaveText('Rivenditori');
  await page.getByTestId('campo-oggetto').fill('Pompa');
  await page.getByTestId('crea').click();
  await expect(page).toHaveURL(/\/gestione\/preventivi\/9$/);
  expect(inviati['preventivo'].listinoId).toBe(1);
  // L'editor porta il cursore sulla riga nuova poco dopo l'apertura: scrivendo prima, l'elenco si chiude.
  await expect(page.getByTestId('nuova-riga').locator('input')).toBeFocused();
  await page.getByTestId('nuova-riga').locator('input').fill('pom');
  await expect(page.getByTestId('voce').first()).toContainText('70,00');
  await page.getByTestId('voce').first().click();
  await expect.poll(() => inviati['righe']?.sezioni![0].righe[0]?.prezzoUnitario).toBe(70);
  expect(inviati['righe'].listinoId).toBe(1);

  await page.goto('/gestione/commesse/5');
  await expect(listinoScelto(page)).toHaveText('Rivenditori');
  await expect(page.getByTestId('campo-listino')).toBeDisabled();
  await page.locator('ion-button[data-testid="saldo"]').click();
  await expect(page).toHaveURL(/\/gestione\/fatture\/20$/);
  await expect(page.getByTestId('righe')).toContainText('70,00');

  await page.goto('/gestione/fatture/nuova');
  await page.getByTestId('cliente').locator('input').fill('Camper');
  await page.getByTestId('voce').first().click();
  await expect(listinoScelto(page)).toHaveText('Rivenditori');
  await page.getByTestId('campo-articolo').locator('input').fill('pom');
  await page.getByTestId('voce').first().click();
  await expect(page.getByTestId('riga-prezzo')).toHaveValue('70');
  await expect(page.getByTestId('campo-articolo').locator('input')).toHaveValue('');
  await page.getByTestId('campo-listino').selectOption({ label: 'Prezzo base' });
  await page.getByTestId('ricalcola').click();
  await expect(page.getByTestId('riga-prezzo')).toHaveValue('80');
  await page.getByTestId('salva').click();
  await expect.poll(() => inviati['fattura']?.righe?.[0]).toMatchObject({ articoloId: 5, prezzoUnitario: 80 });
  expect(inviati['fattura'].listinoId).toBeNull();
});
