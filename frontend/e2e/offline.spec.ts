import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const oggi = iso(new Date());
const inizioCache = iso(new Date(Date.now() - 27 * 86_400_000));

const cataloghi = {
  attivita: [{ id: 1, nome: 'Tosatura prato' }, { id: 2, nome: 'Potatura siepi' }],
  attrezzature: [{ id: 5, nome: 'Tosaerba', tipoCosto: 'Orario', unitaMisura: 'h' }],
  mezzi: [{ id: 2, nome: 'Furgone Ducato', targa: 'AB123CD' }],
  passoMinuti: 15,
};
const clienti = [{
  id: 12, nome: 'Giulia Verdi',
  indirizzi: [{ id: 41, etichetta: 'Villa', indirizzoCompleto: 'Via Roma 12, 20900 Monza (MB)', latitudine: null, longitudine: null, noteAccesso: null, predefinito: true }],
}];

type Corpo = {
  data: string; clienteId: number; indirizzoClienteId: number; mezzoId: number | null; chiaveClient?: string;
  attivita: { tipoAttivitaId: number; minuti: number; descrizione: string | null }[];
  attrezzature: { attrezzaturaId: number; quantita: number }[];
};

const daRichiesta = (id: number, c: Corpo) => ({
  id, data: c.data, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 12, 20900 Monza (MB)',
  indirizzoEtichetta: 'Villa', mezzoId: c.mezzoId, mezzoNome: c.mezzoId ? 'Furgone Ducato' : null, kmManuali: null, note: null,
  minutiTotali: c.attivita.reduce((s, r) => s + r.minuti, 0),
  attivita: c.attivita.map((r) => ({ ...r, nome: cataloghi.attivita.find((a) => a.id === r.tipoAttivitaId)!.nome })),
  attrezzature: [], avvisi: [], colleghiIds: [],
});

async function accedi(page: Page) {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'luca@test.it', nomeVisualizzato: 'Luca', gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Operatore', registraOre: true }],
    },
  }));
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
}

/** API simulata; `rifiuta` = titolo del 409 con cui il server rifiuta i nuovi interventi. */
async function simulaApi(page: Page, opzioni: { rifiuta?: string } = {}) {
  const archivio: ReturnType<typeof daRichiesta>[] = [];
  const post: Corpo[] = [];
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    const periodo = /^periodi\/(\d+)\/(\d+)$/.exec(percorso);
    if (periodo) return r.fulfill({ json: { anno: Number(periodo[1]), mese: Number(periodo[2]), stato: 'Aperto', modificabile: true } });
    if (percorso === 'interventi/suggerimenti') return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });
    if (percorso === 'proposte' || percorso === 'assenze') return r.fulfill({ json: [] });
    if (percorso === 'interventi' && req.method() === 'GET') {
      const dal = url.searchParams.get('dal')!;
      const al = url.searchParams.get('al')!;
      return r.fulfill({ json: archivio.filter((i) => i.data >= dal && i.data <= al) });
    }
    if (percorso === 'interventi' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Corpo;
      post.push(corpo);
      if (opzioni.rifiuta) {
        return r.fulfill({ status: 409, contentType: 'application/problem+json', json: { status: 409, title: opzioni.rifiuta, type: 'conflitto' } });
      }
      const nuovo = daRichiesta(100 + archivio.length, corpo);
      archivio.push(nuovo);
      return r.fulfill({ status: 201, json: nuovo });
    }
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });
  return { archivio, post };
}

/** Apre Oggi e aspetta la prima sincronizzazione (interventi delle ultime 4 settimane in copia locale). */
async function apriOggi(page: Page) {
  const sincronizzato = page.waitForResponse((r) => r.url().includes(`/interventi?dal=${inizioCache}&al=${oggi}`));
  await page.goto('/oggi');
  await sincronizzato;
  await expect(page.getByTestId('totale-ore')).toHaveText('0 h');

  // Con ng serve non c'è il service worker che in produzione precarica tutti i chunk: offline il chunk del modulo
  // (caricato in modo lazy) non arriverebbe e la navigazione fallirebbe. Lo si apre una volta finché c'è rete.
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();
  await expect(page.getByTestId('salva')).toBeVisible();
  await page.goBack();
  await expect(page).toHaveURL(/\/oggi(\?.*)?$/);
  await expect(page.getByTestId('totale-ore')).toBeVisible();
}

/** Nuovo intervento di 1 h da Giulia Verdi col furgone. */
async function registra(page: Page) {
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();
  await page.getByTestId('cerca-cliente').locator('input').fill('verdi');
  await page.getByTestId('opzione-cliente').click();
  await page.getByTestId('mezzo-2').click();
  await page.getByTestId('salva').click();
}

test('senza rete l\'intervento si salva sul telefono e parte da solo al ritorno della rete', async ({ page, context }) => {
  await accedi(page);
  const { post } = await simulaApi(page);
  await apriOggi(page);
  await expect(page.getByTestId('barra-offline')).toHaveCount(0);

  await context.setOffline(true);
  await expect(page.getByTestId('barra-offline')).toContainText(/^.*Offline · dati del \d{2}\/\d{2} alle \d{2}:\d{2}$/);

  await registra(page);
  await expect(page.locator('ion-toast')).toContainText('Salvato sul telefono, verrà inviato appena c\'è rete');
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
  const inCoda = page.getByTestId('card-coda');
  await expect(inCoda).toHaveCount(1);
  await expect(inCoda.getByTestId('etichetta-coda')).toHaveText('Da inviare');
  await expect(inCoda).toContainText('Giulia Verdi');
  await expect(inCoda).toContainText('Tosatura prato 1 h');
  await expect(page.getByTestId('totale-ore')).toHaveText('1 h');
  await expect(page.getByTestId('da-inviare')).toContainText('1 intervento da inviare');
  expect(post).toHaveLength(0);

  // Torna la rete: la coda parte da sola, con la chiave generata sul telefono.
  await context.setOffline(false);
  await expect(page.locator('ion-toast').filter({ hasText: '1 intervento inviato' })).toBeVisible();
  await expect(page.getByTestId('card-coda')).toHaveCount(0);
  await expect(page.getByTestId('card-intervento')).toHaveCount(1);
  await expect(page.getByTestId('totale-ore')).toHaveText('1 h');
  await expect(page.getByTestId('barra-stato')).toHaveCount(0);
  expect(post).toHaveLength(1);
  expect(post[0].chiaveClient).toMatch(/^[0-9a-f-]{36}$/);
  expect(post[0]).toMatchObject({ data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: 2 });
});

test('intervento rifiutato dal server resta "Da correggere"; uscendo si chiede conferma', async ({ page, context }) => {
  const motivo = 'Il mese è in verifica: chiedi all\'amministratore';
  await accedi(page);
  const { post } = await simulaApi(page, { rifiuta: motivo });
  await apriOggi(page);

  await context.setOffline(true);
  await registra(page);
  await expect(page.getByTestId('card-coda')).toHaveCount(1);

  await context.setOffline(false);
  const card = page.getByTestId('card-coda');
  await expect(card.getByTestId('etichetta-coda')).toHaveText('Da correggere');
  await expect(card.getByTestId('errore-coda')).toHaveText(motivo);
  await expect(page.getByTestId('totale-ore')).toHaveText('1 h');
  expect(post).toHaveLength(1);

  // Il modulo si riapre con il messaggio del server; la modifica resta sul telefono.
  await card.getByTestId('modifica-coda').click();
  await expect(page.getByTestId('nota-coda')).toContainText(motivo);
  await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi');
  await page.getByTestId('meno').first().click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
  // Rinviato dopo la modifica e di nuovo rifiutato: il server non l'ha salvato.
  await expect.poll(() => post.length).toBe(2);
  expect(post[1].attivita[0].minuti).toBe(45);
  expect(post[1].chiaveClient).toBe(post[0].chiaveClient);
  await expect(page.getByTestId('card-coda').getByTestId('etichetta-coda')).toHaveText('Da correggere');
  await expect(page.getByTestId('totale-ore')).toHaveText('45 min');

  // Uscita con un intervento in coda: avviso e Annulla.
  await page.locator('ion-menu-button').click();
  await page.getByTestId('menu-esci').click();
  const avviso = page.locator('ion-alert');
  await expect(avviso).toContainText('1 intervento non ancora inviato andrà perso');
  await avviso.getByTestId('annulla-uscita').click();
  await expect(page).toHaveURL(/\/oggi/);

  // Scartato: sparisce dalla giornata e dalla barra.
  await page.getByTestId('card-coda').getByTestId('scarta-coda').click();
  await page.locator('ion-alert').getByTestId('conferma-scarta').click();
  await expect(page.getByTestId('card-coda')).toHaveCount(0);
  await expect(page.getByTestId('barra-stato')).toHaveCount(0);
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();

  // Coda vuota: si esce senza conferma.
  await page.locator('ion-menu-button').click();
  await page.getByTestId('menu-esci').click();
  await expect(page).toHaveURL(/\/login/);
});
