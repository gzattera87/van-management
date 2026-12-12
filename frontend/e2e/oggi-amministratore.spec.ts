import { expect, test, type Browser, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const giorni = (n: number) => { const d = new Date(); d.setDate(d.getDate() + n); return iso(d); };
const ieri = giorni(-1);
// Un giorno feriale futuro: le assenze di più giorni saltano fine settimana e festivi (compito del server, qui simulato).
const futuro = giorni(3);

const ANNA = 1; // l'Amministratore
const LUCA = 10;
const NOMI: Record<number, string> = { [ANNA]: 'Anna Neri', [LUCA]: 'Luca Bianchi' };

const indirizzo = { id: 41, etichetta: 'Villa', indirizzoCompleto: 'Via Roma 12, 20900 Monza (MB)', latitudine: null, longitudine: null, noteAccesso: null, predefinito: true };
const cataloghi = {
  attivita: [{ id: 1, nome: 'Tosatura prato' }, { id: 2, nome: 'Potatura siepi' }],
  attrezzature: [], mezzi: [], passoMinuti: 15, colleghi: [],
};

type Registro = { id: number; dipendenteId: number; data: string; minuti: number; note: string | null };
type Assenza = { id: number; dipendenteId: number; dipendenteNome: string; data: string; tipo: string; giornataIntera: boolean; minuti: number | null; note: string | null };

/** Il "server" condiviso dalle due sessioni: l'Amministratore scrive per Luca, Luca legge i propri dati. */
function creaServer() {
  const interventi: Registro[] = [];
  const assenze: Assenza[] = [];
  const scritture: { metodo: string; percorso: string; corpo: Record<string, unknown> | null }[] = [];

  const dto = (i: Registro) => ({
    id: i.id, data: i.data, dipendenteId: i.dipendenteId, dipendenteNome: NOMI[i.dipendenteId], clienteId: 12, clienteNome: 'Giulia Verdi',
    indirizzoClienteId: 41, indirizzo: indirizzo.indirizzoCompleto, indirizzoEtichetta: 'Villa', mezzoId: null, mezzoNome: null,
    kmManuali: null, note: i.note, minutiTotali: i.minuti, avvisi: [], colleghiIds: [], importoTotale: 99,
    attivita: [{ tipoAttivitaId: 1, nome: 'Tosatura prato', minuti: i.minuti, descrizione: null, tariffaApplicata: 33, importo: 99 }],
    attrezzature: [],
  });
  /** Come il server per l'Operatore: nessun importo né tariffa. */
  const dtoPersonale = (i: Registro) => {
    const { dipendenteId: _d, dipendenteNome: _n, importoTotale: _t, ...resto } = dto(i);
    return { ...resto, attivita: resto.attivita.map(({ tariffaApplicata: _a, importo: _i, ...r }) => r) };
  };
  const corpoIntervento = (c: Record<string, any>) => ({ minuti: c['attivita'][0].minuti as number, note: (c['note'] as string | null) ?? null, data: c['data'] as string });
  const nuoveAssenze = (c: Record<string, any>, dipendenteId: number): Assenza[] => {
    const nuove: Assenza[] = [];
    for (const g = new Date(`${c['dal']}T12:00`); iso(g) <= (c['al'] ?? c['dal']); g.setDate(g.getDate() + 1))
      nuove.push({ id: 500 + assenze.length + nuove.length, dipendenteId, dipendenteNome: NOMI[dipendenteId], data: iso(g), tipo: c['tipo'], giornataIntera: c['giornataIntera'], minuti: c['minuti'], note: c['note'] });
    return nuove;
  };

  async function collega(page: Page, io: number, ruolo: 'Amministratore' | 'Operatore') {
    await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
    await page.route('**/api/v1/me', (r) => r.fulfill({
      json: {
        id: io, email: `${ruolo}@test.it`, nomeVisualizzato: NOMI[io], gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: io, ruolo, registraOre: true }],
      },
    }));
    await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
      const req = r.request();
      const url = new URL(req.url());
      const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
      const q = url.searchParams;
      const corpo = req.postData() ? (req.postDataJSON() as Record<string, any>) : null;
      const metodo = req.method();
      if (metodo !== 'GET') scritture.push({ metodo, percorso, corpo });
      const tra = (a: { data: string }) => a.data >= q.get('dal')! && a.data <= (q.get('al') ?? q.get('dal'))!;

      if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
      if (percorso === 'clienti') return r.fulfill({ json: [{ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo] }] });
      if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 12, stato: 'Aperto', modificabile: true } });
      if (percorso === 'proposte' || percorso === 'agenda' || percorso === 'admin/agenda') return r.fulfill({ json: [] });
      if (percorso === 'interventi/suggerimenti') return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
      if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });

      // Letture personali: solo i dati di chi è collegato.
      if (percorso === 'interventi' && metodo === 'GET') return r.fulfill({ json: interventi.filter((i) => i.dipendenteId === io && tra(i)).map(dtoPersonale) });
      if (percorso === 'assenze' && metodo === 'GET') return r.fulfill({ json: assenze.filter((a) => a.dipendenteId === io && tra(a)) });

      // Area amministrativa: solo per l'Amministratore.
      if (percorso.startsWith('admin/') && ruolo !== 'Amministratore') return r.fulfill({ status: 403, json: {} });
      if (percorso === 'admin/dipendenti') {
        const d = (id: number, nome: string, cognome: string) => ({ id, nome, cognome, email: `${nome}@test.it`, ruolo: id === ANNA ? 'Amministratore' : 'Operatore', registraOre: true, attivo: true, collegato: true });
        return r.fulfill({ json: [d(ANNA, 'Anna', 'Neri'), d(LUCA, 'Luca', 'Bianchi')] });
      }
      if (percorso === 'admin/interventi/giornata') {
        return r.fulfill({ json: interventi.filter((i) => i.dipendenteId === Number(q.get('dipendenteId')) && i.data === q.get('data')).map(dto) });
      }
      if (percorso === 'admin/interventi' && metodo === 'POST') {
        const nuovo: Registro = { id: 300 + interventi.length, dipendenteId: corpo!['dipendenteId'], ...corpoIntervento(corpo!) };
        interventi.push(nuovo);
        return r.fulfill({ status: 201, json: dto(nuovo) });
      }
      const intervento = /^admin\/interventi\/(\d+)$/.exec(percorso);
      if (intervento) {
        const i = interventi.find((x) => x.id === Number(intervento[1]))!;
        if (metodo === 'GET') return r.fulfill({ json: dto(i) });
        if (metodo === 'PUT') { Object.assign(i, corpoIntervento(corpo!)); return r.fulfill({ json: dto(i) }); }
        if (metodo === 'DELETE') { interventi.splice(interventi.indexOf(i), 1); return r.fulfill({ status: 204 }); }
      }
      if (percorso === 'admin/assenze' && metodo === 'GET') {
        return r.fulfill({ json: assenze.filter((a) => a.dipendenteId === Number(q.get('dipendenteId')) && tra(a)) });
      }
      if (percorso === 'admin/assenze' && metodo === 'POST') {
        const nuove = nuoveAssenze(corpo!, corpo!['dipendenteId']);
        assenze.push(...nuove);
        return r.fulfill({ status: 201, json: nuove });
      }
      return r.fulfill({ status: 404, json: {} });
    });
  }

  return { collega, interventi, assenze, scritture };
}

async function nuovaSessione(browser: Browser) {
  const contesto = await browser.newContext({ viewport: { width: 390, height: 844 } });
  return contesto.newPage();
}

test('l\'Amministratore sceglie Luca, registra un intervento su ieri, lo corregge e registra ferie future; Luca li vede', async ({ page, browser }) => {
  const server = creaServer();
  await server.collega(page, ANNA, 'Amministratore');
  await page.goto(`/oggi?data=${ieri}`);
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();

  // Filtro "Persona": preimpostato su sé stesso, poi Luca.
  const filtro = page.getByTestId('filtro-persona');
  await expect(filtro).toBeVisible();
  await filtro.click();
  await page.locator('ion-select-popover').getByText('Luca Bianchi').click();
  await expect(page).toHaveURL(new RegExp(`dipendente=${LUCA}`));
  await expect(page.getByTestId('giorno')).toContainText('Luca Bianchi');
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();

  // "+": il campo "Persona" è già su Luca; si registra su ieri.
  await page.getByTestId('nuovo').click();
  await expect(page.getByTestId('campo-persona')).toBeVisible();
  await expect(page.getByTestId('campo-persona')).toContainText('Luca Bianchi');
  await expect(page.getByTestId('chip-colleghi')).toHaveCount(0);
  await page.getByTestId('cerca-cliente').locator('input').fill('verdi');
  await page.getByTestId('opzione-cliente').click();
  await page.getByTestId('mezzo-nessuno').click();
  await page.getByTestId('durata-120').click();
  await page.getByTestId('salva').click();

  // Si torna su ieri, sempre su Luca, con l'intervento nel suo totale.
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${ieri}&dipendente=${LUCA}$`));
  await expect(page.getByTestId('card-intervento')).toHaveCount(1);
  await expect(page.getByTestId('totale-ore')).toHaveText('2 h');
  expect(server.scritture.find((s) => s.percorso === 'admin/interventi')!.corpo).toMatchObject({ dipendenteId: LUCA, data: ieri });
  expect(server.interventi).toHaveLength(1);
  expect(server.interventi[0].dipendenteId).toBe(LUCA);

  // Correzione: la persona resta Luca e non si cambia.
  await page.getByTestId('card-intervento').click();
  await expect(page.getByTestId('persona-intervento')).toHaveText('Luca Bianchi');
  await expect(page.getByTestId('campo-persona')).toHaveCount(0);
  await page.getByTestId('durata-240').click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${ieri}&dipendente=${LUCA}$`));
  await expect(page.getByTestId('totale-ore')).toHaveText('4 h');
  const put = server.scritture.find((s) => s.metodo === 'PUT')!;
  expect(put.percorso).toBe(`admin/interventi/${server.interventi[0].id}`);
  expect(put.corpo).not.toHaveProperty('dipendenteId');

  // Ferie future per Luca: dal giorno futuro il "+" apre direttamente il modulo di assenza, con la persona.
  await page.goto(`/oggi?data=${futuro}&dipendente=${LUCA}`);
  await page.getByTestId('nuovo').click();
  await expect(page.getByTestId('campo-persona-assenza')).toContainText('Luca Bianchi');
  await page.getByTestId('tipo-Ferie').click();
  await page.getByTestId('salva-assenza').click();
  await expect(page.locator('ion-toast')).toContainText('Ferie · giornata intera registrata');
  await expect(page.getByTestId('card-assenza')).toContainText('Ferie');
  expect(server.assenze.map((a) => a.dipendenteId)).toEqual([LUCA]);

  // Luca, collegato, vede intervento e ferie, senza importi.
  const paginaLuca = await nuovaSessione(browser);
  await server.collega(paginaLuca, LUCA, 'Operatore');
  await paginaLuca.goto(`/oggi?data=${ieri}`);
  await expect(paginaLuca.getByTestId('card-intervento')).toHaveCount(1);
  await expect(paginaLuca.getByTestId('totale-ore')).toHaveText('4 h');
  await paginaLuca.goto(`/oggi?data=${futuro}`);
  await expect(paginaLuca.getByTestId('card-assenza')).toContainText('Ferie');
  await paginaLuca.context().close();
});

test('un Operatore non vede il filtro "Persona" né il campo "Persona" del modulo', async ({ page }) => {
  const server = creaServer();
  await server.collega(page, LUCA, 'Operatore');
  await page.goto(`/oggi?data=${ieri}&dipendente=${ANNA}`);
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();
  await expect(page.getByTestId('filtro-persona')).toHaveCount(0);
  await expect(page.getByTestId('giorno')).not.toContainText('Anna');

  await page.getByTestId('nuovo').click();
  await expect(page.getByTestId('campo-data')).toBeVisible();
  await expect(page.getByTestId('campo-persona')).toHaveCount(0);
  expect(server.scritture).toEqual([]);
});
