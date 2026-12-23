import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const commessa = {
  id: 5,
  anno: 2027,
  numero: 7,
  tipo: 'Allestimento',
  stato: 'InLavorazione',
  soggettoId: 1,
  soggetto: 'Riva Marco',
  cliente: 'Riva Marco',
  veicoloId: null,
  veicolo: null,
  preventivoId: null,
  preventivo: null,
  titolo: 'Allestimento camper',
  arrivoPrevisto: null,
  consegnaPrevista: null,
  arrivatoIl: null,
  consegnatoIl: null,
  kmArrivo: null,
  noteInterne: null,
  noteOfficina: null,
  motivoAnnullo: null,
  costoPreventivato: 0,
  ricavoPrevisto: 0,
  costoBudget: 0,
  margine: 0,
  costoParziale: false,
  vociSenzaCosto: [],
  totaleAcconti: 0,
  saldo: 0,
  confermaArchiviata: false,
  xmin: 1,
  voci: [],
  fasi: [],
  fasiFatte: 0,
  fasiTotali: 0,
  acconti: [],
  varianti: [],
};

interface Invio {
  righe: { articoloId: number; quantita: number; chiaveClient: string }[];
}

/**
 * Un'azienda con la commessa 7/2027: 11 m di cavo previsti; `invii` raccoglie i prelievi ricevuti. `rete.assente` fa
 * fallire le chiamate: le risposte simulate arrivano anche con il browser offline.
 */
async function prepara(page: Page, invii: Invio[]) {
  const rete = { assente: false };
  let prelevato = 0;
  const materiali = () => [
    {
      articoloId: 3,
      codice: 'CAV',
      descrizione: 'Cavo 2,5 mm',
      unita: 'm',
      previsto: 11,
      prelevato,
      giacenza: 20 - prelevato,
      gestito: true,
      extra: false,
    },
  ];
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [
          { id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Amministratore', registraOre: true },
        ],
      },
    }),
  );
  await page.route('**/health', (r) => (rete.assente ? r.abort('failed') : r.fulfill({ json: { stato: 'ok' } })));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    if (rete.assente) return r.abort('failed');
    const percorso = new URL(r.request().url()).pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'commesse') return r.fulfill({ json: [commessa] });
    if (percorso === 'commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'commesse/5/materiali') return r.fulfill({ json: materiali() });
    if (percorso === 'commesse/5/prelievi') {
      const corpo = r.request().postDataJSON() as Invio;
      invii.push(corpo);
      prelevato += corpo.righe[0].quantita;
      return r.fulfill({ json: { materiali: materiali(), avvisi: [] } });
    }
    if (percorso === 'commesse/5/foto' || percorso === 'articoli/cerca') return r.fulfill({ json: [] });
    if (percorso === 'ore/commesse') return r.fulfill({ json: { passoMinuti: 15, commesse: [] } });
    if (percorso === 'ore') return r.fulfill({ json: [] });
    if (percorso === 'gestione/commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'gestione/commesse/5/ore') {
      return r.fulfill({ json: { minuti: 0, fasi: [], persone: [], righe: [] } });
    }
    if (percorso === 'gestione/soggetti/1/veicoli') return r.fulfill({ json: [] });
    if (percorso === 'gestione/tipi-lavorazione' || percorso === 'gestione/aliquote-iva') {
      return r.fulfill({ json: { elementi: [], totale: 0 } });
    }
    // Le altre sezioni delle pagine non interessano: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });
  return rete;
}

test('Il prelievo dall’officina si vede nella scheda commessa', async ({ page }) => {
  const invii: Invio[] = [];
  await prepara(page, invii);

  await page.goto('/officina/lavori/5');
  await page.getByTestId('preleva').click();
  await expect(page.getByTestId('prelevato')).toContainText('11');
  await expect(page.locator('app-materiali-lavoro')).not.toContainText('€');
  expect(invii).toHaveLength(1);
  expect(invii[0].righe[0]).toMatchObject({ articoloId: 3, quantita: 11 });

  await page.goto('/gestione/commesse/5');
  await expect(page.getByTestId('materiali-commessa').getByTestId('prelevato')).toHaveText('11');
});

test('Senza rete il prelievo va in coda e parte una volta sola al ritorno', async ({ page, context }) => {
  const invii: Invio[] = [];
  const rete = await prepara(page, invii);

  await page.goto('/officina/lavori/5');
  await expect(page.getByTestId('materiale')).toBeVisible();

  rete.assente = true;
  await context.setOffline(true);
  await page.getByTestId('preleva').click();
  await expect(page.getByTestId('movimento-in-coda')).toContainText('Cavo 2,5 mm');
  await expect(page.getByTestId('prelevato')).toContainText('11');
  expect(invii).toHaveLength(0);

  rete.assente = false;
  await context.setOffline(false);
  await expect(page.getByTestId('movimento-in-coda')).toHaveCount(0);
  expect(invii).toHaveLength(1);
});
