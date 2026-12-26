import { expect, test, type Page } from '@playwright/test';

interface Lavoro {
  id: number;
  faseId: number;
  dipendenteId: number;
  data: string;
  minuti: number;
}

const rif = {
  fase: 'Impianto elettrico',
  commessaId: 7,
  commessaAnno: 2027,
  commessaNumero: 7,
  commessaTitolo: 'Camper Rossi',
  veicolo: null,
};

function oggi(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** API simulata con stato: `chi.ruolo` decide chi ha fatto l'accesso al prossimo caricamento. */
async function prepara(page: Page) {
  const chi = { ruolo: 'Ufficio' };
  const lavori: Lavoro[] = [];
  const ore: Record<string, unknown>[] = [];
  const completo = (l: Lavoro) => ({
    ...rif,
    ...l,
    dipendenteNome: 'Luca Verdi',
    oraInizio: null,
    note: null,
    registrati: 0,
    xmin: 1,
  });

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'x@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [
          {
            id: 1,
            ragioneSociale: 'Officina srl',
            dipendenteId: 10,
            ruolo: chi.ruolo,
            registraOre: chi.ruolo === 'Operatore',
          },
        ],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const metodo = req.method();
    const piano = 'gestione/pianificazione';

    if (percorso === piano && metodo === 'GET') return r.fulfill({ json: lavori.map(completo) });
    if (percorso === piano && metodo === 'POST') {
      const l = { ...(req.postDataJSON() as Lavoro), id: lavori.length + 1 };
      lavori.push(l);
      return r.fulfill({ status: 201, json: completo(l) });
    }
    if (percorso === `${piano}/occupazione`) {
      const pianificati = lavori.reduce((s, l) => s + l.minuti, 0);
      return r.fulfill({
        json: {
          passoMinuti: 15,
          persone: [{ id: 10, nome: 'Luca Verdi', collaboratore: true }],
          giorni: [
            {
              data: oggi(),
              lavorativo: true,
              persone: [{ dipendenteId: 10, capienza: 480, pianificati, assenza: 0 }],
            },
          ],
        },
      });
    }
    if (percorso === `${piano}/posti`) {
      return r.fulfill({ json: { posti: null, giorni: [], veicoli: [], daCompletare: [] } });
    }
    if (percorso === `${piano}/da-pianificare`) {
      const residui = 120 - lavori.reduce((s, l) => s + l.minuti, 0);
      return r.fulfill({
        json:
          residui > 0
            ? [
                {
                  ...rif,
                  faseId: 31,
                  residui,
                  scadenza: null,
                  scaduta: false,
                  inizio: null,
                  dipendentePreferitoId: null,
                },
              ]
            : [],
      });
    }
    if (percorso === `${piano}/simula`) {
      return r.fulfill({
        json: {
          dal: oggi(),
          al: oggi(),
          proposte: [{ ...rif, faseId: 31, data: oggi(), dipendenteId: 10, minuti: 120, segnalazioni: [] }],
          nonCollocate: [],
        },
      });
    }
    if (percorso === `${piano}/conferma`) {
      const { proposte } = req.postDataJSON() as { proposte: Lavoro[] };
      for (const p of proposte) lavori.push({ ...p, id: lavori.length + 1 });
      return r.fulfill({ json: { creati: proposte.length } });
    }
    if (percorso === 'agenda') {
      return r.fulfill({
        json: lavori.map((l) => ({ ...rif, ...l, lavoroId: l.id, oraInizio: null, note: null, registrati: 0 })),
      });
    }
    if (percorso === 'ore/commesse') {
      return r.fulfill({
        json: {
          passoMinuti: 15,
          commesse: [
            {
              id: 7,
              anno: 2027,
              numero: 7,
              titolo: 'Camper Rossi',
              cliente: 'Riva Marco',
              veicolo: null,
              stato: 'InLavorazione',
              fasi: [{ id: 31, descrizione: 'Impianto elettrico', stato: 'DaFare' }],
            },
          ],
        },
      });
    }
    if (percorso === 'ore' && metodo === 'GET') return r.fulfill({ json: [] });
    if (percorso === 'ore' && metodo === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      ore.push(corpo);
      return r.fulfill({ status: 201, json: { ...corpo, id: 1, avvisi: [] } });
    }
    return r.fulfill({ json: [] });
  });
  return { chi, lavori, ore };
}

test("Si pianifica un lavoro, l'Operatore lo vede in agenda e registra le ore", async ({ page }) => {
  const api = await prepara(page);
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/gestione/pianificazione');

  await page.getByTestId('fase-da-pianificare').click();
  await page.getByTestId('lavoro-data').fill(oggi());
  await page.getByTestId('lavoro-ore').fill('2');
  await page.getByTestId('lavoro-salva').click();
  await expect(page.getByTestId('persona-10')).toContainText('Collaboratore');
  await expect(page.getByTestId(`cella-10-${oggi()}`).getByTestId('lavoro')).toContainText('Camper Rossi');
  await expect(page.getByTestId('fase-da-pianificare')).toHaveCount(0);

  api.chi.ruolo = 'Operatore';
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/officina/oggi');
  await expect(page.getByTestId('agenda-voce')).toContainText('Impianto elettrico');

  await page.getByTestId('agenda-registra').click();
  await expect(page.getByTestId('durata-scelta')).toHaveText('2 h');
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  expect(api.ore).toHaveLength(1);
  expect(api.ore[0]).toMatchObject({ commessaId: 7, faseId: 31, minuti: 120, lavoroPianificatoId: 1 });
});

test('La simulazione resta in anteprima finché non si conferma', async ({ page }) => {
  const api = await prepara(page);
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/gestione/pianificazione');

  await page.getByTestId('simula').click();
  await expect(page.getByTestId('proposta')).toHaveCount(1);
  expect(api.lavori).toHaveLength(0);

  // Tolta l'unica proposta non resta nulla da confermare.
  await page.getByTestId('proposta').click();
  await expect(page.getByTestId('conferma-simulazione')).toHaveJSProperty('disabled', true);
  await page.getByTestId('proposta').click();
  await page.getByTestId('conferma-simulazione').click();

  await expect(page.getByTestId('lavoro')).toHaveCount(1);
  await expect(page.getByTestId('anteprima')).toHaveCount(0);
});

test('Il trascinamento dalla colonna su una cella apre il lavoro su quella persona e quel giorno', async ({ page }) => {
  await prepara(page);
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/gestione/pianificazione');

  const cella = page.getByTestId(`cella-10-${oggi()}`);
  await page.getByTestId('fase-da-pianificare').hover();
  await page.mouse.down();
  await cella.hover();
  await cella.hover();
  await page.mouse.up();

  await expect(page.getByTestId('lavoro-data')).toHaveValue(oggi());
  await expect(page.getByTestId('lavoro-ore')).toHaveValue('2');
});

test('La vista mese mostra occupazione, posti superati e commesse senza date', async ({ page }) => {
  await prepara(page);
  await page.route('**/gestione/pianificazione/posti?**', (r) =>
    r.fulfill({
      json: {
        posti: 2,
        giorni: [{ data: oggi(), occupati: 3, superato: true }],
        veicoli: [],
        daCompletare: [
          { commessaId: 8, anno: 2027, numero: 8, titolo: 'Furgone', mancaArrivo: true, mancaConsegna: false },
        ],
      },
    }),
  );
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/gestione/pianificazione');
  await page.getByTestId('vista-mese').click();

  await expect(page.getByTestId(`giorno-${oggi()}`).getByTestId('posti')).toHaveText('3/2 posti');
  await expect(page.getByTestId('da-completare')).toContainText('manca l’arrivo');
});

test("Sul telefono l'agenda resta leggibile senza rete", async ({ page }) => {
  const api = await prepara(page);
  api.chi.ruolo = 'Operatore';
  api.lavori.push({ id: 1, faseId: 31, dipendenteId: 10, data: oggi(), minuti: 90 });
  await page.goto('/officina/oggi');
  await expect(page.getByTestId('agenda-voce')).toContainText('Camper Rossi');

  // Il server non risponde più: tornando su "Oggi" c'è la copia sul dispositivo.
  await page.route('**/api/v1/aziende/1/**', (r) => r.abort('failed'));
  await page.getByTestId('scheda-storico').click();
  await page.getByTestId('scheda-oggi').click();
  await expect(page.getByTestId('agenda-voce')).toContainText('1 h 30');
});

test('Nel profilo si spengono i promemoria e si rigenera il link del calendario', async ({ page }) => {
  await prepara(page);
  let attivi = true;
  let link = 'primo';
  const calendario = () => ({
    url: `https://api.test/calendario/${link}.ics`,
    webcalUrl: `webcal://api.test/calendario/${link}.ics`,
    googleUrl: 'https://calendar.google.com/calendar/r',
  });
  await page.route('**/api/v1/aziende/1/preferenze', (r) => {
    if (r.request().method() === 'PUT')
      attivi = (r.request().postDataJSON() as { promemoriaAttivi: boolean }).promemoriaAttivi;
    return r.fulfill({ json: { promemoriaAttivi: attivi } });
  });
  await page.route('**/api/v1/aziende/1/calendario', (r) => r.fulfill({ json: calendario() }));
  await page.route('**/api/v1/aziende/1/calendario/rigenera', (r) => {
    link = 'secondo';
    return r.fulfill({ json: calendario() });
  });
  await page.goto('/profilo');

  await page.getByTestId('promemoria').click();
  await expect.poll(() => attivi).toBe(false);
  await page.getByTestId('calendario-rigenera').click();
  await page.getByTestId('conferma').click();
  await expect(page.getByTestId('calendario-url')).toHaveValue(/secondo/);
});

test('Nella scheda commessa si impostano i vincoli di una fase', async ({ page }) => {
  await prepara(page);
  const fase = (id: number, descrizione: string) => ({
    id,
    tipoLavorazioneId: null,
    descrizione,
    minutiPrevisti: 60,
    stato: 'DaFare',
    fattaIl: null,
    fattaDa: null,
    nonPrimaDel: null,
    entroIl: null,
    dipendentePreferitoId: null,
    dopoFaseId: null,
  });
  const commessa = {
    id: 5,
    anno: 2027,
    numero: 7,
    tipo: 'Intervento',
    stato: 'InLavorazione',
    soggettoId: 1,
    soggetto: 'Riva Marco',
    titolo: 'Camper Rossi',
    voci: [],
    vociSenzaCosto: [],
    fasi: [fase(31, 'Impianto'), fase(32, 'Collaudo')],
    acconti: [],
    varianti: [],
    xmin: 1,
  };
  let inviati: unknown = null;
  await page.route('**/api/v1/aziende/1/gestione/commesse/5', (r) => r.fulfill({ json: commessa }));
  await page.route('**/api/v1/aziende/1/gestione/commesse/5/fasi/32/vincoli', (r) => {
    inviati = r.request().postDataJSON();
    return r.fulfill({ json: commessa });
  });
  await page.goto('/gestione/commesse/5');

  await page.getByText('Vincoli di pianificazione').click();
  const collaudo = page.getByTestId('vincoli-fase').nth(1);
  await collaudo.getByTestId('vincolo-entro').fill('2027-03-19');
  await collaudo.getByTestId('vincolo-preferito').selectOption({ label: 'Luca Verdi' });
  await collaudo.getByTestId('vincolo-dopo').selectOption({ label: 'Impianto' });
  await collaudo.getByTestId('vincoli-salva').click();

  await expect
    .poll(() => inviati)
    .toEqual({ nonPrimaDel: null, entroIl: '2027-03-19', dipendentePreferitoId: 10, dopoFaseId: 31 });
});
