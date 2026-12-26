import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

interface Rata {
  percentuale: number;
  giorni: number;
  fineMese: boolean;
  giorniDopo: number;
}

const trentaGiorni = {
  id: 1,
  nome: '30 giorni',
  descrizione: null,
  predefinita: true,
  attivo: true,
  rate: [{ percentuale: 100, giorni: 30, fineMese: false, giorniDopo: 0 }],
  xmin: 1,
};
const contanti = { id: 2, nome: 'Contanti', codice: 'MP01', predefinita: true, attivo: true, xmin: 1 };

const soggetto = {
  id: 1,
  nomeCompleto: 'Camper Sud srl',
  forma: 'Azienda',
  statoCliente: 'Cliente',
  fornitore: false,
  denominazione: 'Camper Sud srl',
  idPaese: 'IT',
  consegnaDiversa: false,
  attivo: true,
  listinoId: null,
  condizioneVenditaId: null,
  modalitaVenditaId: null,
  condizioneAcquistoId: null,
  modalitaAcquistoId: null,
};

const rateProposte = [
  { data: '2027-04-30', importo: 478.8 },
  { data: '2027-05-31', importo: 478.8 },
];

/** Il server è finto: le scadenze sono quelle che il vero calcola per 957,60 € a 30/60 fine mese. */
async function prepara(page: Page) {
  const inviati = {
    condizione: null as { nome: string; rate: Rata[] } | null,
    soggetto: null as { condizioneVenditaId: number | null } | null,
    emissione: null as { scadenze: unknown } | null,
    incasso: null as { metodo: string; importo: number } | null,
  };
  const condizioni = () => [
    trentaGiorni,
    ...(inviati.condizione ? [{ ...trentaGiorni, ...inviati.condizione, id: 3, predefinita: false }] : []),
  ];
  const fattura = () => ({
    id: 12,
    tipo: 'Fattura',
    stato: inviati.emissione ? 'Emessa' : 'Bozza',
    anno: 2027,
    numero: inviati.emissione ? 1 : null,
    numeroStampato: inviati.emissione ? '1/2027' : null,
    data: '2027-03-15',
    soggettoId: 1,
    nomeCliente: 'Camper Sud srl',
    cliente: {},
    commessaId: 5,
    commessa: '7/2027',
    fatturaOrigineId: null,
    causale: 'Saldo commessa 7/2027',
    note: null,
    modalitaPagamento: 'MP01',
    condizionePagamentoId: 3,
    condizioneDescrizione: '30/60 fine mese',
    modalitaPagamentoId: 2,
    modalitaNome: 'Contanti',
    bolloVirtuale: false,
    bolloSuggerito: false,
    imponibile: 784.92,
    iva: 172.68,
    totale: 957.6,
    riepilogo: [],
    modificabile: !inviati.emissione,
    righeModificabili: false,
    listinoId: null,
    listinoModificabile: false,
    righe: [],
    scadenze: inviati.emissione ? rateProposte.map((r, i) => ({ id: i + 1, pagato: 0, ...r })) : [],
    scadenzeProposte: inviati.emissione ? [] : rateProposte,
    noteCredito: [],
    origine: null,
    acconti: [],
    emessaIl: null,
    xmin: 1,
  });
  const voce = () => ({
    id: 1,
    verso: 'Incasso',
    data: '2027-04-30',
    descrizione: 'Fattura 1/2027',
    soggettoId: 1,
    soggetto: 'Camper Sud srl',
    fatturaId: 12,
    fatturaFornitoreId: null,
    importo: 478.8,
    pagato: inviati.incasso?.importo ?? 0,
    residuo: inviati.incasso ? 0 : 478.8,
    scaduta: false,
    sollecitataIl: null,
    inSerie: false,
    note: null,
    modalita: 'Contanti',
    metodoProposto: 'Contanti',
  });
  const pagina = (elementi: unknown[]) => ({ elementi, totale: elementi.length });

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
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');

    if (percorso === 'admin/condizioni-pagamento') {
      inviati.condizione = req.postDataJSON();
      return r.fulfill({ status: 201, json: condizioni()[1] });
    }
    if (percorso === 'gestione/condizioni-pagamento') return r.fulfill({ json: pagina(condizioni()) });
    if (percorso === 'gestione/modalita-pagamento') return r.fulfill({ json: pagina([contanti]) });
    if (percorso === 'gestione/soggetti/1') {
      if (req.method() === 'PUT') inviati.soggetto = req.postDataJSON();
      return r.fulfill({ json: { ...soggetto, ...inviati.soggetto } });
    }
    if (percorso === 'gestione/fatture/12/emetti') {
      inviati.emissione = req.postDataJSON();
      return r.fulfill({ json: fattura() });
    }
    if (percorso === 'gestione/fatture/12') return r.fulfill({ json: fattura() });
    if (percorso === 'gestione/aliquote-iva') return r.fulfill({ json: pagina([]) });
    if (percorso === 'gestione/scadenze/1/pagamenti') {
      inviati.incasso = req.postDataJSON();
      return r.fulfill({ json: { scadenza: voce(), pagamenti: [] } });
    }
    if (percorso === 'gestione/scadenze/1') return r.fulfill({ json: { scadenza: voce(), pagamenti: [] } });
    if (percorso === 'gestione/scadenze') {
      return r.fulfill({ json: { ...pagina([voce()]), totaleResiduo: voce().residuo, totaleScaduto: 0 } });
    }
    // Le altre sezioni delle pagine non interessano: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });
  return inviati;
}

test('Condizione a due rate: cliente, saldo con due scadenze, incasso con il metodo proposto', async ({ page }) => {
  const inviati = await prepara(page);

  await page.goto('/gestione/condizioni-pagamento/nuova');
  await page.getByTestId('campo-nome').locator('input').fill('30/60 fine mese');
  await page.getByTestId('rata-percentuale').fill('50');
  await expect(page.getByTestId('salva')).toHaveClass(/button-disabled/);
  await page.getByTestId('rata-fine-mese').check();
  await page.getByTestId('aggiungi-rata').click();
  await expect(page.getByTestId('totale-percentuali')).toContainText('100%');
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/gestione\/condizioni-pagamento$/);
  expect(inviati.condizione).toMatchObject({
    nome: '30/60 fine mese',
    rate: [
      { percentuale: 50, giorni: 30, fineMese: true },
      { percentuale: 50, giorni: 60, fineMese: true },
    ],
  });

  await page.goto('/gestione/soggetti/1');
  await page.getByTestId('vendita-condizione').selectOption({ label: '30/60 fine mese' });
  await page.getByTestId('salva').click();
  await expect.poll(() => inviati.soggetto?.condizioneVenditaId).toBe(3);

  // La bozza del saldo, come la crea il server dal preventivo accettato.
  await page.goto('/gestione/fatture/12');
  await expect(page.getByTestId('scadenza-proposta')).toHaveCount(2);
  await page.getByTestId('emetti').click();
  await expect(page.getByTestId('scadenza')).toHaveCount(2);
  expect(inviati.emissione!.scadenze).toBeNull();

  await page.goto('/gestione/scadenzario');
  await page.getByTestId('apri').click();
  await expect(page.getByTestId('pagamento-metodo')).toHaveValue('Contanti');
  await page.getByTestId('registra-pagamento').click();
  await expect.poll(() => inviati.incasso).toMatchObject({ metodo: 'Contanti', importo: 478.8 });
});
