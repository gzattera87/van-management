import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

/** Una fattura scaduta da 957,60 €: il mock tiene in memoria i pagamenti, con gli importi calcolati come sul server. */
async function prepara(page: Page, pagamenti: { importo: number }[]) {
  const pagato = () => pagamenti.reduce((s, p) => s + p.importo, 0);
  const scadenza = () => ({
    id: 7,
    verso: 'Incasso',
    data: '2027-03-01',
    descrizione: 'Fattura FT 3/2027',
    soggettoId: 2,
    soggetto: 'Riva Marco',
    fatturaId: 3,
    fatturaFornitoreId: null,
    importo: 957.6,
    pagato: pagato(),
    residuo: Math.round((957.6 - pagato()) * 100) / 100,
    scaduta: true,
    sollecitataIl: null,
    inSerie: false,
    note: null,
  });
  const scheda = () => ({
    scadenza: scadenza(),
    pagamenti: pagamenti.map((p, i) => ({
      id: i + 1,
      data: '2027-03-10',
      importo: p.importo,
      metodo: 'Bonifico',
      note: null,
      compensazione: false,
      autore: null,
    })),
  });

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Ufficio', registraOre: true }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const url = new URL(r.request().url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'gestione/scadenze/previsione') {
      let saldo = Number(url.searchParams.get('saldo'));
      return r.fulfill({
        json: {
          saldoIniziale: saldo,
          scadute: { incassi: 957.6, pagamenti: 0 },
          settimane: Array.from({ length: 12 }, (_, i) => {
            const incassi = [1500, 0, 2400, 300, 0, 4200, 800, 0, 1000, 0, 600, 2000][i];
            const pagamenti = [800, 2100, 500, 3900, 800, 1200, 0, 800, 2600, 800, 300, 800][i];
            saldo += incassi - pagamenti;
            const giorno = (g: number) => new Date(Date.UTC(2027, 2, 8 + g)).toISOString().slice(0, 10);
            return { dal: giorno(7 * i), al: giorno(7 * i + 6), incassi, pagamenti, saldo };
          }),
        },
      });
    }
    if (percorso === 'gestione/scadenze/7/pagamenti') {
      pagamenti.push(r.request().postDataJSON() as { importo: number });
      return r.fulfill({ status: 201, json: scheda() });
    }
    if (percorso === 'gestione/scadenze/7') return r.fulfill({ json: scheda() });
    if (percorso === 'gestione/scadenze') {
      const elementi = url.searchParams.get('verso') === 'Pagamento' ? [] : [scadenza()];
      return r.fulfill({
        json: {
          elementi,
          totale: elementi.length,
          totaleResiduo: elementi.length ? scadenza().residuo : 0,
          totaleScaduto: elementi.length ? scadenza().residuo : 0,
        },
      });
    }
    if (percorso === 'gestione/fatture-fornitori') {
      return r.fulfill({ json: { elementi: [], totale: 0, ultimaImportazione: null } });
    }
    if (percorso === 'gestione/fatture-fornitori/importazione/anteprima') {
      return r.fulfill({
        json: [
          {
            chiave: '0-0',
            file: 'it001.xml',
            stato: 'Valido',
            errori: [],
            fornitoreId: null,
            fornitore: 'Ricambi Srl',
            nuovoFornitore: true,
            partitaIva: '09876543210',
            tipoDocumento: 'TD01',
            numero: 'A/1',
            data: '2027-03-01',
            imponibile: 100,
            iva: 22,
            totale: 122,
            scadenze: [{ data: '2027-04-30', importo: 122 }],
            ordini: [],
          },
        ],
      });
    }
    if (percorso === 'gestione/fatture-fornitori/importazione/conferma') {
      return r.fulfill({ json: { registrate: 1, scartate: [] } });
    }
    return r.fulfill({ json: {} });
  });
}

test('incasso parziale dalla pagina dello scadenzario', async ({ page }) => {
  const pagamenti: { importo: number }[] = [];
  await prepara(page, pagamenti);
  await page.goto('/gestione/scadenzario');

  const riga = page.getByTestId('scadenza');
  await expect(riga).toContainText('Fattura FT 3/2027');
  await expect(riga.getByTestId('sollecita')).toBeVisible();
  await riga.getByTestId('apri').click();
  await page.getByTestId('pagamento-importo').fill('500');
  await page.getByTestId('registra-pagamento').click();

  await expect(riga.getByTestId('residuo')).toContainText('457,60');
  await expect(page.getByTestId('pagamenti')).toContainText('500,00');
  expect(pagamenti).toHaveLength(1);
});

test('previsione con il saldo inserito a mano', async ({ page }, info) => {
  await prepara(page, []);
  await page.goto('/gestione/scadenzario');
  await page.getByTestId('vista-previsione').click();
  await page.getByTestId('saldo-cassa').fill('1000');
  await page.getByTestId('saldo-cassa').blur();

  await expect(page.getByTestId('previsione-tabella')).toContainText('1700,00');
  await expect(page.getByTestId('previsione-scadute')).toContainText('957,60');
  await page.screenshot({ path: info.outputPath('previsione.png') });
});

test('importazione di una fattura di un fornitore nuovo', async ({ page }) => {
  await prepara(page, []);
  await page.goto('/gestione/fatture-fornitori');
  await page
    .getByTestId('file')
    .setInputFiles({ name: 'it001.xml', mimeType: 'text/xml', buffer: Buffer.from('<a/>') });

  await expect(page.getByTestId('nuovo-fornitore')).toContainText('09876543210');
  await page.getByTestId('conferma').click();
  await expect(page.getByTestId('esito')).toContainText('Registrate: 1');
});
