import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const commessa = {
  id: 5,
  anno: 2027,
  numero: 7,
  tipo: 'Intervento',
  stato: 'InLavorazione',
  soggettoId: 1,
  soggetto: 'Riva Marco',
  cliente: 'Riva Marco',
  veicoloId: null,
  veicolo: null,
  preventivoId: null,
  preventivo: null,
  titolo: 'Sostituzione pompa',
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

const bozza = {
  id: 12,
  tipo: 'Fattura',
  stato: 'Bozza',
  anno: 2027,
  numero: null,
  numeroStampato: null,
  data: '2027-03-10',
  soggettoId: 1,
  nomeCliente: 'Riva Marco',
  cliente: {},
  commessaId: 5,
  commessa: '7/2027',
  fatturaOrigineId: null,
  causale: 'Commessa 7/2027',
  note: null,
  modalitaPagamento: 'MP05',
  condizionePagamentoId: null,
  modalitaPagamentoId: null,
  bolloVirtuale: false,
  bolloSuggerito: false,
  imponibile: 115,
  iva: 25.3,
  totale: 140.3,
  riepilogo: [{ percentuale: 22, natura: null, imponibile: 115, iva: 25.3 }],
  nomeFile: null,
  emessaIl: null,
  caricataIl: null,
  motivoScarto: null,
  modificabile: true,
  righeModificabili: true,
  righe: [riga(1, 'Cavo 2,5 mm', 'm', 3, 5), riga(2, 'Manodopera senza lavorazione: indica il prezzo', 'h', 2, 50)],
  scadenze: [],
  scadenzeProposte: [],
  noteCredito: [],
  origine: null,
  acconti: [],
  xmin: 1,
};

function riga(id: number, descrizione: string, unitaMisura: string, quantita: number, prezzoUnitario: number) {
  return {
    id,
    tipo: 'Normale',
    descrizione,
    unitaMisura,
    quantita,
    prezzoUnitario,
    scontoPercento: 0,
    aliquotaIvaId: 1,
    percentualeIva: 22,
    importo: quantita * prezzoUnitario,
  };
}

/** Un'azienda vuota con un cliente: l'intervento, le ore e il prelievo nascono durante il test. */
async function prepara(page: Page) {
  const inviati = { commessa: null as unknown, minuti: 0, prelevato: 0, ricarico: null as number | null };
  const materiali = () =>
    inviati.prelevato === 0
      ? []
      : [
          {
            articoloId: 3,
            codice: 'CAV',
            descrizione: 'Cavo 2,5 mm',
            unita: 'm',
            previsto: 0,
            prelevato: inviati.prelevato,
            giacenza: 20 - inviati.prelevato,
            gestito: true,
            extra: true,
          },
        ];
  const consuntivo = () => {
    const costi = { manodopera: inviati.minuti / 3, materiali: inviati.prelevato * 2, altro: 0 };
    const totale = costi.manodopera + costi.materiali;
    return {
      commessaId: 5,
      stima: false,
      conPreventivo: false,
      ricavo: 115,
      origineRicavo: 'DaFatturare',
      previsto: { manodopera: 0, materiali: 0, altro: 0, totale: 0 },
      effettivo: { ...costi, totale },
      marginePrevisto: null,
      margine: 115 - totale,
      minutiPrevisti: 0,
      minuti: inviati.minuti,
      parziale: false,
      mancanze: [],
      residuo: 115,
      chiuso: false,
      chiusoIl: null,
      chiusoDa: null,
      motivoRiapertura: null,
      articoli: [],
      lavorazioni: [],
    };
  };
  const vuota = { elementi: [], totale: 0 };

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
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const scrittura = req.method() === 'POST';

    if (percorso === 'gestione/soggetti') {
      const trovati = url.searchParams.get('ruolo') === 'cliente' ? [{ id: 1, nomeCompleto: 'Riva Marco' }] : [];
      return r.fulfill({ json: { elementi: trovati, totale: trovati.length } });
    }
    if (percorso === 'gestione/soggetti/1/veicoli') return r.fulfill({ json: [] });
    if (percorso === 'gestione/commesse' && scrittura) {
      inviati.commessa = req.postDataJSON();
      return r.fulfill({ status: 201, json: commessa });
    }
    if (percorso === 'gestione/commesse/5' || percorso === 'commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'commesse') return r.fulfill({ json: [commessa] });

    if (percorso === 'ore/commesse') {
      const scelta = {
        id: 5,
        anno: 2027,
        numero: 7,
        titolo: commessa.titolo,
        cliente: commessa.cliente,
        veicolo: null,
        stato: commessa.stato,
        fasi: [],
      };
      return r.fulfill({ json: { passoMinuti: 15, commesse: [scelta] } });
    }
    if (percorso === 'ore') {
      if (!scrittura) return r.fulfill({ json: [] });
      inviati.minuti += (req.postDataJSON() as { minuti: number }).minuti;
      return r.fulfill({ status: 201, json: { id: 1, avvisi: [] } });
    }

    if (percorso === 'articoli/cerca') {
      return r.fulfill({
        json: [{ id: 3, codice: 'CAV', descrizione: 'Cavo 2,5 mm', unita: 'm', giacenza: 20 }],
      });
    }
    if (percorso === 'commesse/5/materiali') return r.fulfill({ json: materiali() });
    if (percorso === 'commesse/5/prelievi') {
      inviati.prelevato += (req.postDataJSON() as { righe: { quantita: number }[] }).righe[0].quantita;
      return r.fulfill({ json: { materiali: materiali(), avvisi: [] } });
    }
    if (percorso === 'commesse/5/foto') return r.fulfill({ json: [] });

    if (percorso === 'gestione/commesse/5/ore') {
      return r.fulfill({ json: { minuti: inviati.minuti, fasi: [], persone: [], righe: [] } });
    }
    if (percorso === 'gestione/commesse/5/costi') return r.fulfill({ json: [] });
    if (percorso === 'admin/commesse/5/consuntivo') return r.fulfill({ json: consuntivo() });
    if (percorso === 'gestione/commesse/5/fatturazione') {
      return r.fulfill({
        json: {
          imponibile: 0,
          iva: 0,
          totale: 0,
          fatturato: 0,
          residuo: 0,
          residuoPerAliquota: [],
          rate: [],
          fatture: [],
          puoiFatturare: false,
          motivo: null,
        },
      });
    }
    if (percorso === 'gestione/commesse/5/fatture/consuntivo') {
      inviati.ricarico = (req.postDataJSON() as { ricaricoEsterni: number }).ricaricoEsterni;
      return r.fulfill({ status: 201, json: bozza });
    }
    if (percorso === 'gestione/fatture/12') return r.fulfill({ json: bozza });
    if (percorso === 'gestione/aliquote-iva') {
      return r.fulfill({
        json: { elementi: [{ id: 1, descrizione: 'IVA 22%', percentuale: 22, attiva: true }], totale: 1 },
      });
    }
    if (percorso === 'gestione/tipi-lavorazione') return r.fulfill({ json: vuota });
    // Le altre sezioni delle pagine non interessano: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });
  return inviati;
}

test('Intervento aperto, ore, prelievo e fattura a consuntivo', async ({ page }) => {
  const inviati = await prepara(page);

  await page.goto('/gestione/commesse/nuova');
  await page.getByTestId('campo-cliente').locator('input').fill('Riva');
  await page.getByTestId('voce').first().click();
  await page.getByTestId('campo-titolo').fill(commessa.titolo);
  await page.getByTestId('crea').click();
  await expect(page).toHaveURL(/\/gestione\/commesse\/5$/);
  expect(inviati.commessa).toMatchObject({ tipo: 'Intervento', soggettoId: 1 });

  await page.goto('/officina/registra');
  await page.getByTestId('campo-commessa').selectOption({ index: 1 });
  await page.getByTestId('durata-120').click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  expect(inviati.minuti).toBe(120);

  await page.goto('/officina/lavori/5');
  await page.getByTestId('cerca-materiale').fill('CAV');
  await page.getByTestId('quantita-extra').fill('3');
  await page.getByTestId('preleva-extra').click();
  await expect(page.getByTestId('prelevato')).toContainText('3');
  expect(inviati.prelevato).toBe(3);

  await page.goto('/gestione/commesse/5');
  await expect(page.getByTestId('riga-materiali')).toContainText('6,00');
  await expect(page.getByTestId('ricavo')).toContainText('115,00');
  await page.getByTestId('ricarico').fill('10');
  await page.getByTestId('fattura-consuntivo').click();

  await expect(page).toHaveURL(/\/gestione\/fatture\/12$/);
  expect(inviati.ricarico).toBe(10);
  // La bozza di un intervento senza preventivo si può ritoccare prima di emetterla.
  await expect(page.getByTestId('riga-descrizione')).toHaveCount(2);
  await expect(page.getByTestId('emetti')).toBeVisible();
});
