import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

interface Arrivo {
  conferma: boolean;
  righe: { rigaOrdineId: number; quantita: number; costoUnitario: number | null }[];
}

/**
 * Una batteria da ordinare (ne servono 3): il mock tiene in memoria l'ordine, gli arrivi e la giacenza, con le stesse
 * regole del server.
 */
async function prepara(page: Page, arrivi: Arrivo[]) {
  let stato = 'Bozza';
  let ricevuto = 0;
  const ordine = () => ({
    id: 4,
    anno: 2027,
    numero: 1,
    stato,
    fornitoreId: 2,
    fornitore: 'Elettroforniture srl',
    data: '2027-03-01',
    consegnaPrevista: '2027-03-08',
    note: null,
    totale: 1830,
    inviatoIl: null,
    inRitardo: false,
    xmin: 1,
    righe: [
      {
        id: 11,
        articoloId: 3,
        codice: 'BAT',
        gestito: true,
        commessaId: null,
        commessa: null,
        codiceFornitore: 'F-BAT',
        descrizione: 'Batteria 100 Ah',
        unitaMisura: 'pz',
        quantita: 3,
        prezzoUnitario: 610,
        scontoPercento: 0,
        importo: 1830,
        ricevuto,
        costoNetto: 610,
      },
    ],
    arrivi: arrivi.map((a, i) => ({
      id: 20 + i,
      data: '2027-03-08',
      riferimentoDdt: null,
      annullato: false,
      autore: null,
      creatoIl: '2027-03-08T10:00:00Z',
      righe: [{ rigaOrdineId: 11, descrizione: 'Batteria 100 Ah', quantita: a.righe[0].quantita, costoUnitario: 610 }],
    })),
  });
  const giacenza = () => ({
    articoloId: 3,
    codice: 'BAT',
    descrizione: 'Batteria 100 Ah',
    unita: 'pz',
    giacenza: ricevuto,
    impegnato: 3,
    disponibile: ricevuto - 3,
    scortaMinima: null,
    sottoScorta: false,
    costoMedio: 610,
    valore: ricevuto * 610,
    inArrivo: stato === 'Inviato' ? 3 - ricevuto : 0,
    consegnaPrevista: stato === 'Inviato' ? '2027-03-08' : null,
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
    const percorso = url.pathname.replace('/api/v1/aziende/1/gestione/', '');
    if (percorso === 'acquisti/da-ordinare') {
      const riga = {
        articoloId: 3,
        codice: 'BAT',
        descrizione: 'Batteria 100 Ah',
        unita: 'pz',
        impegnato: 3,
        scortaMinima: null,
        giacenza: 0,
        inArrivo: 0,
        daOrdinare: 3,
        codiceFornitore: 'F-BAT',
        prezzo: 610,
        dataBisogno: '2027-03-13',
      };
      const gruppi = [{ fornitoreId: 2, fornitore: 'Elettroforniture srl', righe: [riga] }];
      return r.fulfill({ json: stato === 'Bozza' ? gruppi : [] });
    }
    if (percorso === 'acquisti/ordini/da-fabbisogno') return r.fulfill({ status: 201, json: ordine() });
    if (percorso === 'acquisti/ordini') return r.fulfill({ json: { elementi: [], totale: 0 } });
    if (percorso === 'acquisti/ordini/4') return r.fulfill({ json: ordine() });
    if (percorso === 'acquisti/ordini/4/invia') {
      stato = 'Inviato';
      return r.fulfill({ json: ordine() });
    }
    if (percorso === 'acquisti/ordini/4/arrivi') {
      const corpo = r.request().postDataJSON() as Arrivo;
      const quantita = corpo.righe[0].quantita;
      if (ricevuto + quantita > 3 && !corpo.conferma) {
        return r.fulfill({
          status: 409,
          contentType: 'application/problem+json',
          body: JSON.stringify({ type: 'oltre-ordinato', title: 'È più dell’ordinato: conferma per registrarlo' }),
        });
      }
      arrivi.push(corpo);
      ricevuto += quantita;
      if (ricevuto >= 3) stato = 'Chiuso';
      return r.fulfill({ json: { ordine: ordine(), prezziDaAggiornare: [] } });
    }
    if (percorso === 'magazzino') return r.fulfill({ json: { elementi: [giacenza()], totale: 1 } });
    // Non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });
}

test('Dal fabbisogno all’ordine, all’arrivo, alla giacenza', async ({ page }) => {
  const arrivi: Arrivo[] = [];
  await prepara(page, arrivi);

  await page.goto('/gestione/acquisti');
  await expect(page.getByTestId('da-ordinare')).toContainText('Batteria 100 Ah');
  await page.getByTestId('crea-ordine').click();

  await expect(page.getByTestId('titolo')).toContainText('1/2027');
  await expect(page.getByTestId('totale')).toContainText('1830,00');
  await page.getByTestId('invia').click();
  await page.getByTestId('conferma').click();
  await expect(page.getByTestId('stato')).toHaveText('Inviato');

  // Arrivo parziale: le quantità che mancano sono già scritte.
  await page.getByTestId('registra-arrivo').click();
  await expect(page.getByTestId('arrivo-quantita')).toHaveValue('3');
  await page.getByTestId('arrivo-quantita').fill('2');
  await page.getByTestId('arrivo-salva').click();
  await expect(page.getByTestId('ricevuto')).toHaveText('2');
  expect(arrivi[0].righe[0]).toEqual({ rigaOrdineId: 11, quantita: 2, costoUnitario: null });

  // Più dell'ordinato: serve la conferma.
  await page.getByTestId('registra-arrivo').click();
  await expect(page.getByTestId('arrivo-quantita')).toHaveValue('1');
  await page.getByTestId('arrivo-quantita').fill('2');
  await page.getByTestId('arrivo-salva').click();
  await page.getByTestId('conferma').click();
  await expect(page.getByTestId('stato')).toHaveText('Chiuso');
  expect(arrivi[1].conferma).toBe(true);

  await page.goto('/gestione/magazzino');
  await expect(page.getByTestId('riga')).toContainText('4 pz');
});
