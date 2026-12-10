import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000 });

async function accedi(page: Page, ruolo: 'Operatore' | 'Amministratore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'giulio@test.it', nomeVisualizzato: 'Giulio', gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo, registraOre: true }],
    },
  }));
}

const fatturazione = (x: Record<string, unknown> = {}) =>
  ({ stato: 'DaFatturare', numeroFattura: null, dataFattura: null, totaleFatturato: null, note: null, totaleCambiato: false, ...x });

const anomalia = (chiave: string, tipo: string, descrizione: string, interventiIds: number[] = []) =>
  ({ chiave, tipo, descrizione, bloccante: false, data: '2026-11-03', dipendenteId: 10, clienteId: 12, interventiIds });

/** API amministrativa di novembre 2026 simulata con stato in memoria; `richieste` raccoglie metodo, percorso e corpo. */
async function simulaChiusura(page: Page) {
  const s = {
    stato: 'Aperto' as 'Aperto' | 'InVerifica' | 'Chiuso',
    imponibile: 1234.56,
    anomalie: [
      anomalia('TrasfertaDoppia:2:41:2026-11-03', 'TrasfertaDoppia', 'Trasferta doppia: Luca Bianchi e Marco Rossi con Furgone Ducato da Giulia Verdi (Villa) lun 03/11', [7, 8]),
      anomalia('GiornoSenzaOre:11:2026-11-12', 'GiornoSenzaOre', 'Marco Rossi: nessun intervento mer 12/11'),
    ],
    fatturazione: fatturazione(),
  };
  const richieste: { metodo: string; percorso: string; corpo: unknown }[] = [];
  const iva = () => Math.round(s.imponibile * 22) / 100;
  const riga = () => ({
    clienteId: 12, nome: 'Giulia Verdi', minuti: 1800, manodopera: s.imponibile, attrezzature: 0, trasferte: 0,
    imponibile: s.imponibile, iva: iva(), totale: s.imponibile + iva(), fatturazione: s.fatturazione,
  });

  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = decodeURIComponent(url.pathname.replace('/api/v1/aziende/1/', ''));
    const corpo = req.postData() ? req.postDataJSON() : null;
    richieste.push({ metodo: req.method(), percorso: percorso + url.search, corpo });
    const p = 'admin/periodi/2026/11';

    // Un 404 sotto /aziende fa rileggere i permessi e torna alla home (interceptor): le letture della shell rispondono.
    if (percorso === 'cataloghi') return r.fulfill({ json: { attivita: [], attrezzature: [], mezzi: [], passoMinuti: 15 } });
    if (percorso === 'clienti') return r.fulfill({ json: [] });
    // Sincronizzazione offline della shell: interventi delle ultime 4 settimane.
    if (percorso === 'interventi') return r.fulfill({ json: [] });
    if (percorso === 'admin/periodi') {
      return r.fulfill({
        json: Array.from({ length: 12 }, (_, i) => ({
          mese: i + 1, stato: i + 1 === 11 ? s.stato : 'Aperto', interventi: 0, minuti: 0, imponibile: 0,
          clientiDaFatturare: i + 1 === 11 && s.stato === 'Chiuso' && s.fatturazione.stato === 'DaFatturare' ? 1 : 0, clientiTotaleCambiato: 0,
        })),
      });
    }
    if (percorso === p) {
      return r.fulfill({
        json: {
          anno: 2026, mese: 11, stato: s.stato, chiusoIl: null, registro: [],
          kpi: { interventi: 42, minuti: 1800, clienti: 1, dipendenti: 2, imponibile: s.imponibile },
          anomalie: s.stato === 'Chiuso' ? [] : s.anomalie, anomalieIgnorate: 2 - s.anomalie.length,
          clientiFatturati: s.fatturazione.stato === 'Fatturato' ? 1 : 0, clientiDaFatturare: 0,
        },
      });
    }
    if (percorso === `${p}/clienti`) {
      return r.fulfill({ json: { anno: 2026, mese: 11, stato: s.stato, clienti: [riga()], minuti: 1800, imponibile: s.imponibile, iva: iva(), totale: s.imponibile + iva() } });
    }
    if (percorso === `${p}/avvia-verifica`) {
      s.stato = 'InVerifica';
      return r.fulfill({ json: { anno: 2026, mese: 11, stato: s.stato, modificabile: true } });
    }
    const ignora = /^admin\/periodi\/2026\/11\/anomalie\/(.+)\/ignora$/.exec(percorso);
    if (ignora) {
      s.anomalie = s.anomalie.filter((a) => a.chiave !== ignora[1]);
      return r.fulfill({ status: 204 });
    }
    if (percorso === `${p}/ricalcola`) {
      const nuovo = { totaleAttuale: s.imponibile, totaleNuovo: 1250.56, variazioni: [{ interventoId: 7, data: '2026-11-03', dipendente: 'Luca Bianchi', cliente: 'Giulia Verdi', prima: 64, dopo: 80 }] };
      if (url.searchParams.get('simula') !== 'true') s.imponibile = 1250.56;
      return r.fulfill({ json: nuovo });
    }
    if (percorso === `${p}/chiudi`) {
      if (!(corpo as { confermaAnomalie: boolean }).confermaAnomalie && s.anomalie.length) {
        return r.fulfill({ status: 409, contentType: 'application/problem+json', json: { status: 409, title: 'Ci sono anomalie da confermare', anomalie: s.anomalie } });
      }
      s.stato = 'Chiuso';
      return r.fulfill({ json: { anno: 2026, mese: 11, stato: s.stato, modificabile: false } });
    }
    if (percorso === `${p}/clienti/12`) {
      return r.fulfill({
        json: {
          azienda: { ragioneSociale: 'Verde srl', partitaIva: '01234567890', sede: null },
          cliente: { id: 12, nome: 'Giulia Verdi', tipo: 'Privato', partitaIva: null, codiceFiscale: null, codiceSdi: null, pec: null, email: null },
          anno: 2026, mese: 11, statoPeriodo: s.stato, provvisorio: s.stato !== 'Chiuso',
          indirizzi: [{
            indirizzoId: 41, etichetta: 'Villa', indirizzo: 'Via Roma 12, 20900 Monza (MB)', minuti: 1800, subtotale: s.imponibile,
            interventi: [{ id: 7, data: '2026-11-03', dipendenteId: 10, dipendente: 'Luca Bianchi', minuti: 1800, totale: s.imponibile,
              attivita: [{ attivita: 'Tosatura prato', descrizione: null, minuti: 1800, tariffa: 41.15, importo: s.imponibile }], attrezzature: [], trasferta: null }],
          }],
          perAttivita: [{ voce: 'Tosatura prato', minuti: 1800, importo: s.imponibile }], perDipendente: [{ voce: 'Luca Bianchi', minuti: 1800, importo: s.imponibile }],
          minuti: 1800, manodopera: s.imponibile, attrezzature: 0, trasferte: 0, imponibile: s.imponibile, aliquotaIva: 22, iva: iva(),
          totale: s.imponibile + iva(), fatturazione: s.fatturazione,
        },
      });
    }
    if (percorso === `${p}/clienti/12/pdf`) {
      return r.fulfill({
        status: 200, body: '%PDF-1.7 rapportino',
        headers: {
          'content-type': 'application/pdf',
          'content-disposition': 'attachment; filename=green-sheets_2026-11_Giulia-Verdi.pdf; filename*=UTF-8\'\'green-sheets_2026-11_Giulia-Verdi.pdf',
          'access-control-expose-headers': 'Content-Disposition',
        },
      });
    }
    if (percorso === `${p}/clienti/12/fatturazione`) {
      const f = corpo as { stato: string; numeroFattura: string; dataFattura: string };
      s.fatturazione = fatturazione({ ...f, totaleFatturato: s.imponibile + iva() });
      return r.fulfill({ json: riga() });
    }
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });
  return { stato: s, richieste };
}

test('Percorso completo: verifica → ricalcolo → chiusura → PDF → fatturato', async ({ page }) => {
  await accedi(page, 'Amministratore');
  const { richieste } = await simulaChiusura(page);

  await page.goto('/mese?anno=2026&mese=11');
  await expect(page.getByTestId('mese')).toHaveText('novembre 2026');
  await expect(page.getByTestId('stato')).toHaveText('Aperto');
  await expect(page.getByTestId('anomalia')).toHaveCount(2);

  // Anomalia ignorata: sparisce.
  await page.getByTestId('gruppo-GiornoSenzaOre').locator('xpath=following-sibling::ion-list[1]').getByTestId('ignora').click();
  await expect(page.getByTestId('anomalia')).toHaveCount(1);
  expect(richieste.some((r) => r.metodo === 'POST' && r.percorso === 'admin/periodi/2026/11/anomalie/GiornoSenzaOre:11:2026-11-12/ignora')).toBe(true);
  // La trasferta doppia porta ai due interventi.
  await expect(page.getByTestId('apri-intervento')).toHaveCount(2);

  // Verifica.
  await page.getByTestId('avvia-verifica').click();
  await expect(page.getByTestId('stato')).toHaveText('In verifica');

  // Ricalcolo con anteprima, poi applicazione.
  await page.getByTestId('ricalcola').click();
  // it-IT non raggruppa sempre le migliaia a 4 cifre: il punto è facoltativo.
  await expect(page.getByTestId('totale-attuale')).toHaveText(/1\.?234,56\s*€/);
  await expect(page.getByTestId('totale-nuovo')).toHaveText(/1\.?250,56\s*€/);
  await expect(page.getByTestId('variazione')).toHaveCount(1);
  await page.getByTestId('applica-ricalcolo').click();
  await expect(page.getByTestId('kpi-imponibile')).toHaveText(/1\.?250,56\s*€/);
  expect(richieste.filter((r) => r.percorso.startsWith('admin/periodi/2026/11/ricalcola')).map((r) => r.percorso))
    .toEqual(['admin/periodi/2026/11/ricalcola?simula=true', 'admin/periodi/2026/11/ricalcola']);

  // Chiusura: anomalie da confermare, poi chiuso.
  await page.getByTestId('chiudi').click();
  const alert = page.locator('ion-alert');
  await expect(alert).toContainText("C'è 1 anomalia non risolta");
  await alert.getByRole('button', { name: 'Chiudi il mese' }).click();
  await expect(page.getByTestId('stato')).toHaveText('Chiuso');
  expect(richieste.filter((r) => r.percorso === 'admin/periodi/2026/11/chiudi').map((r) => r.corpo))
    .toEqual([{ confermaAnomalie: false }, { confermaAnomalie: true }]);
  await expect(page.getByTestId('badge-fatturazione')).toHaveText('Da fatturare');
  await expect(page.getByTestId('da-fatturare-11')).toHaveText('1');
  await expect(page.getByTestId('card-anomalie')).toHaveCount(0);

  // Report del cliente e PDF.
  await page.getByTestId('riga-cliente').click();
  await expect(page.getByTestId('titolo-report')).toHaveText('Giulia Verdi');
  await expect(page.getByTestId('provvisorio')).toHaveCount(0);
  await expect(page.getByTestId('totale')).toHaveText(/1\.?525,68\s*€/);
  const download = page.waitForEvent('download');
  await page.getByTestId('scarica-pdf').click();
  expect((await download).suggestedFilename()).toBe('green-sheets_2026-11_Giulia-Verdi.pdf');

  // Fatturato con numero e data.
  await page.getByTestId('stato-fatturazione').click();
  await page.locator('ion-popover').getByText('Fatturato', { exact: true }).click();
  await expect(page.getByTestId('salva-fatturazione')).toHaveAttribute('disabled');
  await page.getByTestId('numero-fattura').locator('input').fill('45/2026');
  await page.getByTestId('data-fattura').locator('input').fill('2026-12-05');
  await page.getByTestId('salva-fatturazione').click();
  await expect(page.getByTestId('card-fatturazione').getByTestId('badge-fatturazione')).toHaveText('Fatturato n. 45/2026');
  expect(richieste.find((r) => r.metodo === 'PUT')?.corpo).toEqual({ stato: 'Fatturato', numeroFattura: '45/2026', dataFattura: '2026-12-05', note: null });
});

test('Operatore: mese chiuso alle modifiche in Oggi e Storico', async ({ page }) => {
  await accedi(page, 'Operatore');
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const percorso = new URL(r.request().url()).pathname.replace('/api/v1/aziende/1/', '');
    if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 11, stato: 'InVerifica', modificabile: false } });
    if (percorso === 'interventi') return r.fulfill({ json: [] });
    if (percorso === 'interventi/riepilogo-mese') return r.fulfill({ json: { giorni: [], minutiTotali: 0 } });
    if (percorso === 'assenze') return r.fulfill({ json: [] });
    if (percorso === 'cataloghi') return r.fulfill({ json: { attivita: [], attrezzature: [], mezzi: [], passoMinuti: 15 } });
    if (percorso === 'clienti') return r.fulfill({ json: [] });
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });

  await page.goto('/oggi');
  await expect(page.getByTestId('mese-chiuso')).toHaveText(/Mese chiuso alle modifiche/);
  await expect(page.getByTestId('nuovo-intervento')).toHaveCount(0);

  await page.goto('/storico');
  await expect(page.getByTestId('mese-chiuso')).toHaveText(/Mese chiuso alle modifiche/);
});
