import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const oggi = iso(new Date());

const cataloghi = {
  attivita: [{ id: 2, nome: 'Potatura siepi' }], attrezzature: [], mezzi: [{ id: 2, nome: 'Furgone Ducato', targa: 'AB123CD' }],
  passoMinuti: 15, colleghi: [],
};
const clienti = [{
  id: 12, nome: 'Giulia Verdi', indirizzi: [{
    id: 41, etichetta: 'Villa', indirizzoCompleto: 'Via Roma 12, 20900 Monza (MB)', latitudine: null, longitudine: null,
    noteAccesso: null, predefinito: true,
  }],
}];
const persone = [
  { id: 10, nome: 'Luca', cognome: 'Bianchi', email: 'luca@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true },
  { id: 11, nome: 'Marco', cognome: 'Rossi', email: 'marco@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true },
];

interface Lavoro {
  data: string; oraInizio: string | null; clienteId: number; indirizzoClienteId: number; dipendentiIds: number[];
  attivita: { tipoAttivitaId: number; minuti: number | null; descrizione: string | null }[]; note: string | null;
}
/** Il "server": un lavoro pianificato e chi l'ha già registrato, condivisi tra le sessioni. */
interface Archivio { lavoro: Lavoro | null; svolti: Map<number, number>; interventi: Record<string, unknown>[] }

const attivitaPreviste = (l: Lavoro) => l.attivita.map((a) => ({ ...a, nome: 'Potatura siepi' }));
const indirizzo = { clienteNome: 'Giulia Verdi', indirizzo: 'Via Roma 12, 20900 Monza (MB)', indirizzoEtichetta: 'Villa' };

async function sessione(page: Page, archivio: Archivio, dipendenteId: number, ruolo: 'Amministratore' | 'Operatore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: dipendenteId, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId, ruolo, registraOre: ruolo === 'Operatore' }],
    },
  }));
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
    const stato = (id: number) => (archivio.svolti.has(id) ? 'Svolto' : 'DaFare');
    const l = archivio.lavoro;

    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    if (percorso === 'admin/dipendenti') return r.fulfill({ json: persone });
    if (percorso === 'admin/lista-lavori') return r.fulfill({ json: [] });
    if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 12, stato: 'Aperto', modificabile: true } });
    if (percorso === 'proposte' || percorso === 'assenze') return r.fulfill({ json: [] });
    if (percorso === 'interventi/suggerimenti') {
      return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    }
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });

    if (percorso === 'admin/lavori-pianificati/occupazione') {
      // Due dipendenti da 8 h; il lavoro (se c'è) occupa le sue durate per ogni assegnato.
      const url = new URL(req.url());
      const giorni = [];
      for (let d = new Date(`${url.searchParams.get('dal')}T12:00:00`); iso(d) <= url.searchParams.get('al')!; d.setDate(d.getDate() + 1)) {
        const data = iso(d);
        const minuti = l && l.data === data ? l.attivita.reduce((s, a) => s + (a.minuti ?? 0), 0) : 0;
        const dipendenti = persone.map((p) => ({
          dipendenteId: p.id, minutiPianificati: l?.dipendentiIds.includes(p.id) ? minuti : 0, minutiCapienza: 480, stima: false,
          assenteGiornata: false, minutiAssenza: 0, oreGiornata: 8,
        }));
        giorni.push({
          data, minutiPianificati: dipendenti.reduce((s, x) => s + x.minutiPianificati, 0), minutiCapienza: 960, stima: false, dipendenti,
        });
      }
      return r.fulfill({ json: { giorni } });
    }
    if (percorso === 'admin/lavori-pianificati') {
      if (req.method() === 'POST') {
        archivio.lavoro = req.postDataJSON() as Lavoro;
        return r.fulfill({ status: 201, json: {} });
      }
      return r.fulfill({
        json: l ? [{
          ...indirizzo, id: 7, data: l.data, oraInizio: l.oraInizio, clienteId: l.clienteId, indirizzoClienteId: l.indirizzoClienteId,
          note: l.note, stato: 'Pianificato', minutiPrevisti: null, attivita: attivitaPreviste(l),
          dipendenti: l.dipendentiIds.map((id) => {
            const p = persone.find((x) => x.id === id)!;
            return { dipendenteId: id, nome: p.nome, cognome: p.cognome, stato: stato(id), assente: false, interventoId: archivio.svolti.get(id) ?? null };
          }),
        }] : [],
      });
    }
    if (percorso === 'agenda') {
      return r.fulfill({
        json: l?.dipendentiIds.includes(dipendenteId) ? [{
          ...indirizzo, lavoroId: 7, data: l.data, oraInizio: l.oraInizio, clienteId: l.clienteId, indirizzoClienteId: l.indirizzoClienteId,
          indirizzoCompleto: indirizzo.indirizzo, attivita: attivitaPreviste(l), note: l.note, colleghi: ['Marco'],
          stato: stato(dipendenteId), interventoId: archivio.svolti.get(dipendenteId) ?? null,
        }] : [],
      });
    }
    if (percorso === 'interventi' && req.method() === 'GET') return r.fulfill({ json: archivio.interventi });
    if (percorso === 'interventi' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      const nuovo = {
        ...corpo, ...indirizzo, id: 100, mezzoNome: 'Furgone Ducato', minutiTotali: 120, avvisi: [], colleghiIds: [],
        attivita: [{ tipoAttivitaId: 2, nome: 'Potatura siepi', minuti: 120, descrizione: null }], attrezzature: [],
      };
      archivio.interventi.push(nuovo);
      if (corpo['lavoroPianificatoId'] === 7) archivio.svolti.set(dipendenteId, 100);
      return r.fulfill({ status: 201, json: nuovo });
    }
    return r.fulfill({ status: 404, json: {} });
  });
}

test('dal lavoro pianificato all\'intervento registrato', async ({ browser }) => {
  const archivio: Archivio = { lavoro: null, svolti: new Map(), interventi: [] };

  const ufficio = await (await browser.newContext()).newPage();
  await sessione(ufficio, archivio, 1, 'Amministratore');
  await ufficio.goto('/pianificazione');
  await ufficio.getByTestId('nuovo-lavoro').click();
  await ufficio.getByTestId('lavoro-opzione-cliente').click();
  await ufficio.getByTestId('assegna-10').click();
  await ufficio.getByTestId('assegna-11').click();
  await ufficio.getByTestId('lavoro-attivita-2').click();
  await ufficio.getByTestId('lavoro-durata-120').click();
  await ufficio.getByTestId('salva-lavoro').click();
  await expect(ufficio.getByTestId('stato-10')).toContainText('Da fare');
  expect(archivio.lavoro).toMatchObject({ data: oggi, clienteId: 12, indirizzoClienteId: 41, dipendentiIds: [10, 11] });

  const luca = await (await browser.newContext()).newPage();
  await sessione(luca, archivio, 10, 'Operatore');
  await luca.goto('/oggi');
  await expect(luca.getByTestId('card-lavoro')).toContainText('Giulia Verdi · Villa');
  await expect(luca.getByTestId('card-lavoro')).toContainText('Potatura siepi 2 h · con Marco');
  await luca.getByTestId('registra-lavoro').click();
  await expect(luca.getByTestId('cliente-scelto')).toContainText('Giulia Verdi · Villa');
  await expect(luca.getByTestId('durata')).toHaveText('2 h');
  await luca.getByTestId('mezzo-2').click();
  await luca.getByTestId('salva').click();
  await expect(luca.getByTestId('lavoro-svolto')).toBeVisible();
  await expect(luca.getByTestId('registra-lavoro')).toHaveCount(0);

  await ufficio.reload();
  await expect(ufficio.getByTestId('stato-10')).toContainText('Svolto');
  await expect(ufficio.getByTestId('stato-11')).toContainText('Da fare');
});

test('vista mensile: occupazione del giorno e ritorno alla settimana', async ({ page }) => {
  const archivio: Archivio = {
    lavoro: {
      data: oggi, oraInizio: null, clienteId: 12, indirizzoClienteId: 41, dipendentiIds: [10, 11],
      attivita: [{ tipoAttivitaId: 2, minuti: 120, descrizione: null }], note: null,
    },
    svolti: new Map(), interventi: [],
  };
  await sessione(page, archivio, 1, 'Amministratore');
  await page.goto('/pianificazione');
  await expect(page.getByTestId('stato-10')).toContainText('Da fare');

  await page.getByTestId('vista-mese').click();
  await expect(page.getByTestId('griglia-mese')).toBeVisible();
  const giorno = page.getByTestId(`giorno-mese-${oggi}`);
  await expect(giorno.getByTestId('lavori-giorno')).toHaveText('1 lavoro');
  await expect(giorno.getByTestId('occupazione')).toContainText('4/16');

  await giorno.click();
  await expect(page.getByTestId('griglia-mese')).toHaveCount(0);
  await expect(page.getByTestId('stato-10')).toContainText('Da fare');
  await expect(page.locator(`#giorno-${oggi}`).getByTestId('occupazione')).toContainText('4/16 h');

  // La vista scelta resta: tornando su "Mese" e ricaricando la pagina si riapre il mese.
  await page.getByTestId('vista-mese').click();
  await page.reload();
  await expect(page.getByTestId('griglia-mese')).toBeVisible();
});

// --- Trascinamento dei lavori ---

const dipendentiDrag = [...persone, { id: 12, nome: 'Anna', cognome: 'Verdi', email: 'anna@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true }];
const lunedi = (() => {
  const d = new Date();
  d.setDate(d.getDate() - ((d.getDay() + 6) % 7));
  return d;
})();
const giornoSettimana = (n: number) => iso(new Date(lunedi.getFullYear(), lunedi.getMonth(), lunedi.getDate() + n));
const giovedi = giornoSettimana(3);
const venerdi = giornoSettimana(4);

interface LavoroServer { id: number; data: string; clienteNome: string; dipendenti: number[] }

/** Un "server" con due lavori di giovedì (uno di Luca, uno di squadra con Marco) che sa spostarli. */
async function sessioneTrascinamento(page: Page, lavori: LavoroServer[]) {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 1, ruolo: 'Amministratore', registraOre: false }],
    },
  }));
  const dto = (l: LavoroServer) => ({
    id: l.id, data: l.data, oraInizio: null, clienteId: 12, clienteNome: l.clienteNome, indirizzoClienteId: 41,
    indirizzo: 'Via Roma 12, 20900 Monza (MB)', indirizzoEtichetta: 'Villa', note: null, stato: 'Pianificato', minutiPrevisti: 120,
    attivita: [], lavoroDaFareId: null, lavoroDaFareDescrizione: null,
    dipendenti: l.dipendenti.map((id) => {
      const p = dipendentiDrag.find((x) => x.id === id)!;
      return { dipendenteId: id, nome: p.nome, cognome: p.cognome, stato: 'DaFare', assente: false, interventoId: null };
    }),
  });
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'admin/dipendenti') return r.fulfill({ json: dipendentiDrag });
    if (percorso === 'admin/lista-lavori') return r.fulfill({ json: [] });
    if (['interventi', 'proposte', 'assenze'].includes(percorso)) return r.fulfill({ json: [] });
    if (percorso === 'admin/lavori-pianificati/occupazione') {
      const giorni = [];
      for (let d = new Date(`${url.searchParams.get('dal')}T12:00:00`); iso(d) <= url.searchParams.get('al')!; d.setDate(d.getDate() + 1)) {
        const data = iso(d);
        const dipendenti = dipendentiDrag.map((p) => ({
          dipendenteId: p.id, minutiPianificati: lavori.filter((l) => l.data === data && l.dipendenti.includes(p.id)).length * 120,
          minutiCapienza: 480, stima: false, assenteGiornata: false, minutiAssenza: 0, oreGiornata: 8,
        }));
        giorni.push({
          data, minutiPianificati: dipendenti.reduce((s, x) => s + x.minutiPianificati, 0), minutiCapienza: 480 * dipendenti.length,
          stima: false, dipendenti,
        });
      }
      return r.fulfill({ json: { giorni } });
    }
    if (percorso === 'admin/lavori-pianificati') return r.fulfill({ json: lavori.map(dto) });
    const sposta = /^admin\/lavori-pianificati\/(\d+)\/sposta$/.exec(percorso);
    if (sposta && req.method() === 'POST') {
      const l = lavori.find((x) => x.id === Number(sposta[1]))!;
      const corpo = req.postDataJSON() as { data: string; daDipendenteId?: number; aDipendenteId?: number };
      l.data = corpo.data;
      if (corpo.aDipendenteId != null) l.dipendenti = l.dipendenti.map((id) => (id === corpo.daDipendenteId ? corpo.aDipendenteId! : id));
      return r.fulfill({ json: dto(l) });
    }
    return r.fulfill({ status: 404, json: {} });
  });
}

const nuoviLavori = (): LavoroServer[] => [
  { id: 7, data: giovedi, clienteNome: 'Giulia Verdi', dipendenti: [10] },
  { id: 8, data: giovedi, clienteNome: 'Condominio Le Rose', dipendenti: [10, 11] },
];

async function trascina(page: Page, da: ReturnType<Page['locator']>, a: ReturnType<Page['locator']>) {
  const origine = (await da.boundingBox())!;
  const destinazione = (await a.boundingBox())!;
  await page.mouse.move(origine.x + origine.width / 2, origine.y + origine.height / 2);
  await page.mouse.down();
  await page.mouse.move(origine.x + origine.width / 2 + 12, origine.y + origine.height / 2 + 12, { steps: 3 });
  await page.mouse.move(destinazione.x + destinazione.width / 2, destinazione.y + 20, { steps: 12 });
  await page.mouse.up();
}

test.describe('schermo largo', () => {
  test.use({ viewport: { width: 1280, height: 900 }, hasTouch: false, isMobile: false });

  test('trascina un lavoro nella cella di un altro dipendente e un altro giorno, poi Annulla', async ({ page }) => {
    const lavori = nuoviLavori();
    await sessioneTrascinamento(page, lavori);
    await page.goto('/pianificazione');
    const voce = page.getByTestId(`cella-10-${giovedi}`).getByTestId('voce-griglia').filter({ hasText: 'Giulia Verdi' });
    await expect(voce).toBeVisible();

    await trascina(page, voce, page.getByTestId(`cella-12-${venerdi}`));
    await expect(page.getByTestId(`cella-12-${venerdi}`).getByTestId('voce-griglia')).toContainText('Giulia Verdi');
    await expect(page.getByTestId(`cella-10-${giovedi}`).getByTestId('voce-griglia').filter({ hasText: 'Giulia Verdi' })).toHaveCount(0);
    await expect(page.getByTestId(`cella-12-${venerdi}`).getByTestId('occupazione')).toContainText('2/8');
    expect(lavori[0]).toMatchObject({ data: venerdi, dipendenti: [12] });

    await page.getByRole('button', { name: 'Annulla' }).click();
    await expect(page.getByTestId(`cella-10-${giovedi}`).getByTestId('voce-griglia').filter({ hasText: 'Giulia Verdi' })).toBeVisible();
    await expect(page.getByTestId(`cella-12-${venerdi}`).getByTestId('voce-griglia')).toHaveCount(0);
    expect(lavori[0]).toMatchObject({ data: giovedi, dipendenti: [10] });
  });

  test('un lavoro di squadra spostato di giorno chiede conferma', async ({ page }) => {
    const lavori = nuoviLavori();
    await sessioneTrascinamento(page, lavori);
    await page.goto('/pianificazione');
    const voce = () => page.getByTestId(`cella-10-${giovedi}`).getByTestId('voce-griglia').filter({ hasText: 'Condominio Le Rose' });

    await trascina(page, voce(), page.getByTestId(`cella-10-${venerdi}`));
    await expect(page.getByText('Il lavoro si sposta anche per Marco')).toBeVisible();
    await page.getByRole('button', { name: 'Annulla' }).click();
    await expect(voce()).toBeVisible();
    await expect(page.locator('ion-alert')).toHaveCount(0);
    expect(lavori[1].data).toBe(giovedi);

    await trascina(page, voce(), page.getByTestId(`cella-10-${venerdi}`));
    await page.getByRole('button', { name: 'Sposta' }).click();
    await expect(page.getByTestId(`cella-10-${venerdi}`).getByTestId('voce-griglia')).toContainText('Condominio Le Rose');
    await expect(page.getByTestId(`cella-11-${venerdi}`).getByTestId('voce-griglia')).toContainText('Condominio Le Rose');
    expect(lavori[1].data).toBe(venerdi);
  });
});

test('telefono: pressione prolungata e rilascio su un giorno della barra', async ({ page }) => {
  const lavori = nuoviLavori();
  await sessioneTrascinamento(page, lavori);
  await page.goto('/pianificazione');
  const voce = page.getByTestId('gruppo-' + giovedi).getByTestId('voce-lavoro').filter({ hasText: 'Giulia Verdi' });
  await voce.scrollIntoViewIfNeeded();
  const box = (await voce.boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + box.height / 2;

  const cdp = await page.context().newCDPSession(page);
  const tocco = (type: string, px: number, py: number) =>
    cdp.send('Input.dispatchTouchEvent', { type, touchPoints: type === 'touchEnd' ? [] : [{ x: px, y: py }] });
  await tocco('touchStart', x, y);
  await page.waitForTimeout(500); // ritardo di pressione prolungata
  for (let n = 1; n <= 4; n++) { await tocco('touchMove', x, y + 6 * n); await page.waitForTimeout(16); }
  const barra = page.getByTestId('barra-' + venerdi);
  await expect(page.getByTestId('barra-giorni')).toHaveClass(/attiva/);
  const b = (await barra.boundingBox())!;
  for (let n = 1; n <= 20; n++) { await tocco('touchMove', b.x + b.width / 2, y + 24 + ((b.y + b.height / 2 - y - 24) * n) / 20); await page.waitForTimeout(16); }
  await tocco('touchEnd', 0, 0);

  await expect(page.getByTestId('gruppo-' + venerdi).getByTestId('voce-lavoro').filter({ hasText: 'Giulia Verdi' })).toBeVisible();
  expect(lavori[0]).toMatchObject({ data: venerdi, dipendenti: [10] });
});
