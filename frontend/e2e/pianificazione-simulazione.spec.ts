import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000 });

/** L'orologio del browser è fisso a lunedì 14 dicembre 2026: la settimana è tutta da pianificare. */
const LUNEDI = '2026-12-14';
const giorno = (n: number) => `2026-12-${14 + n}`;

const cataloghi = { attivita: [{ id: 2, nome: 'Potatura siepi' }], attrezzature: [], mezzi: [], passoMinuti: 15, colleghi: [] };
const indirizzo = { indirizzo: 'Via Roma 12, 20900 Monza (MB)', indirizzoEtichetta: 'Villa' };
const clienti = [{
  id: 12, nome: 'Giulia Verdi', indirizzi: [{
    id: 41, etichetta: 'Villa', indirizzoCompleto: indirizzo.indirizzo, latitudine: null, longitudine: null, noteAccesso: null,
    predefinito: true,
  }],
}];
const persone = [
  { id: 10, nome: 'Luca', cognome: 'Bianchi', email: 'luca@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true },
];

interface Voce { id: number; descrizione: string; stimaMinuti: number; tipoAttivitaId: number; clienteId: number }
interface Lavoro {
  id: number; data: string; oraInizio: string | null; clienteId: number; indirizzoClienteId: number; dipendentiIds: number[];
  attivita: { tipoAttivitaId: number; minuti: number | null; descrizione: string | null }[]; note: string | null;
  lavoroDaFareId: number | null;
}

/** Il "server": lista lavori e lavori pianificati; l'avanzamento si calcola dai lavori collegati. */
async function sessione(page: Page) {
  const voci: Voce[] = [];
  const lavori: Lavoro[] = [];
  const minutiDi = (l: Lavoro) => l.attivita.reduce((s, a) => s + (a.minuti ?? 0), 0) * l.dipendentiIds.length;
  const dto = (v: Voce) => {
    const pianificati = lavori.filter((l) => l.lavoroDaFareId === v.id).reduce((s, l) => s + minutiDi(l), 0);
    const residui = Math.max(0, v.stimaMinuti - pianificati);
    return {
      ...v, ...indirizzo, tipoAttivitaNome: 'Potatura siepi', clienteNome: 'Giulia Verdi', indirizzoClienteId: 41,
      dipendentePreferitoId: null, dipendentePreferitoNome: null, nonPrimaDel: null, entroIl: null, note: null,
      stato: residui === 0 ? 'Pianificato' : pianificati ? 'InParte' : 'DaPianificare', minutiPianificati: pianificati,
      minutiResidui: residui, minutiOltre: Math.max(0, pianificati - v.stimaMinuti), stima: false, scaduta: false,
    };
  };
  const occupazione = (dal: string, al: string, extra: { data: string; minuti: number }[] = []) => {
    const giorni = [];
    for (let d = new Date(`${dal}T12:00:00Z`); d.toISOString().slice(0, 10) <= al; d.setUTCDate(d.getUTCDate() + 1)) {
      const data = d.toISOString().slice(0, 10);
      const minuti = lavori.filter((l) => l.data === data).reduce((s, l) => s + minutiDi(l), 0)
        + extra.filter((p) => p.data === data).reduce((s, p) => s + p.minuti, 0);
      const dip = {
        dipendenteId: 10, minutiPianificati: minuti, minutiCapienza: 480, stima: false, assenteGiornata: false, minutiAssenza: 0, oreGiornata: 8,
      };
      giorni.push({ data, minutiPianificati: minuti, minutiCapienza: 480, stima: false, dipendenti: [dip] });
    }
    return { giorni };
  };

  await page.clock.setFixedTime(new Date(`${LUNEDI}T09:00:00`));
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 1, ruolo: 'Amministratore', registraOre: false }],
    },
  }));
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const metodo = req.method();

    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    if (percorso === 'admin/dipendenti') return r.fulfill({ json: persone });
    if (percorso === 'interventi') return r.fulfill({ json: [] });

    if (percorso === 'admin/lista-lavori') {
      if (metodo === 'GET') return r.fulfill({ json: voci.map(dto) });
      const nuova = { ...(req.postDataJSON() as Omit<Voce, 'id'>), id: voci.length + 1 };
      voci.push(nuova);
      return r.fulfill({ status: 201, json: dto(nuova) });
    }
    if (percorso === 'admin/lavori-pianificati/simulazione') {
      const proposte = voci.map((v, n) => ({ v, n })).filter(({ v }) => dto(v).minutiResidui > 0).map(({ v, n }) => ({
        lavoroDaFareId: v.id, descrizione: v.descrizione, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzo: indirizzo.indirizzo,
        data: giorno(n), oraInizio: '08:00:00', dipendenteId: 10, minuti: dto(v).minutiResidui, ordine: 0, segnalazioni: [],
      }));
      return r.fulfill({
        json: { dal: LUNEDI, al: giorno(4), proposte, nonCollocate: [], occupazione: occupazione(LUNEDI, giorno(4), proposte) },
      });
    }
    if (percorso === 'admin/lavori-pianificati/simulazione/conferma') {
      const { proposte } = req.postDataJSON() as {
        proposte: { lavoroDaFareId: number; data: string; oraInizio: string; dipendenteId: number; minuti: number }[];
      };
      for (const p of proposte)
        lavori.push({
          id: lavori.length + 1, data: p.data, oraInizio: p.oraInizio, clienteId: 12, indirizzoClienteId: 41,
          dipendentiIds: [p.dipendenteId], attivita: [{ tipoAttivitaId: 2, minuti: p.minuti, descrizione: null }], note: null,
          lavoroDaFareId: p.lavoroDaFareId,
        });
      return r.fulfill({ status: 201, json: proposte });
    }
    if (percorso === 'admin/lavori-pianificati/occupazione')
      return r.fulfill({ json: occupazione(url.searchParams.get('dal')!, url.searchParams.get('al')!) });
    if (percorso === 'admin/lavori-pianificati') {
      return r.fulfill({
        json: lavori.map((l) => ({
          ...l, ...indirizzo, clienteNome: 'Giulia Verdi', stato: 'Pianificato', minutiPrevisti: minutiDi(l),
          attivita: l.attivita.map((a) => ({ ...a, nome: 'Potatura siepi' })),
          dipendenti: [{ dipendenteId: 10, nome: 'Luca', cognome: 'Bianchi', stato: 'DaFare', assente: false, interventoId: null }],
        })),
      });
    }
    const modifica = /^admin\/lavori-pianificati\/(\d+)$/.exec(percorso);
    if (modifica && metodo === 'PUT') {
      const n = lavori.findIndex((l) => l.id === Number(modifica[1]));
      lavori[n] = { ...(req.postDataJSON() as Omit<Lavoro, 'id'>), id: lavori[n].id };
      return r.fulfill({ json: {} });
    }
    return r.fulfill({ status: 404, json: {} });
  });
  return { voci, lavori };
}

async function creaVoce(page: Page, descrizione: string, ore: number) {
  await page.getByTestId('nuovo-lavoro').click();
  await page.getByTestId('voce-descrizione').locator('input').fill(descrizione);
  await page.getByTestId('voce-attivita').click();
  await page.locator('ion-action-sheet button', { hasText: 'Potatura siepi' }).click();
  await page.getByTestId('voce-opzione-cliente').click();
  await page.getByTestId('voce-ore').locator('input').fill(String(ore));
  await page.getByTestId('salva-voce').click();
  await expect(page.getByTestId('salva-voce')).toHaveCount(0);
}

test('dalla lista lavori alla settimana pianificata', async ({ page }) => {
  const server = await sessione(page);
  await page.goto('/pianificazione');

  await page.getByTestId('vista-lista').click();
  await creaVoce(page, 'Rifacimento prato', 4);
  await creaVoce(page, 'Siepe sul retro', 2);
  await expect(page.getByTestId('voce-lista')).toHaveCount(2);
  expect(server.voci.map((v) => v.stimaMinuti)).toEqual([240, 120]);

  await page.getByTestId('vista-settimana').click();
  await page.getByTestId('simula-settimana').click();
  await expect(page.getByTestId('proposta')).toHaveCount(2);
  await expect(page.getByTestId('riepilogo')).toHaveText('2 proposte · 6 h');
  await page.getByTestId('proposta').filter({ hasText: 'Siepe sul retro' }).click();
  await expect(page.getByTestId('riepilogo')).toHaveText('1 proposta · 4 h');
  expect(server.lavori).toHaveLength(0);
  await page.getByTestId('conferma-proposta').click();

  await expect(page.getByTestId('barra-anteprima')).toHaveCount(0);
  await expect(page.getByTestId('voce-lavoro')).toHaveCount(1);
  expect(server.lavori).toMatchObject([{ data: LUNEDI, lavoroDaFareId: 1 }]);

  // Spostato e accorciato a mano: il collegamento resta e la lista si aggiorna.
  await page.getByTestId('voce-lavoro').click();
  await page.getByTestId('lavoro-data').locator('input').fill(giorno(3));
  await page.getByTestId('lavoro-durata-120').click();
  await page.getByTestId('salva-lavoro').click();
  await expect(page.getByTestId('salva-lavoro')).toHaveCount(0);
  expect(server.lavori).toMatchObject([{ data: giorno(3), lavoroDaFareId: 1 }]);

  await page.getByTestId('vista-lista').click();
  const prato = page.getByTestId('voce-lista').filter({ hasText: 'Rifacimento prato' });
  await expect(prato.getByTestId('voce-stato')).toHaveText('In parte pianificato');
  await expect(prato.getByTestId('occupazione')).toContainText('2/4 h');
  await expect(page.getByTestId('voce-lista').filter({ hasText: 'Siepe' }).getByTestId('voce-stato')).toHaveText('Da pianificare');
});
