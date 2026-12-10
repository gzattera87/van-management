import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const giorni = (n: number) => { const d = new Date(); d.setDate(d.getDate() + n); return iso(d); };
const oggi = iso(new Date());
const ieri = giorni(-1);
const settimanaScorsa = giorni(-7);
const ggmm = (s: string) => `${s.slice(8, 10)}/${s.slice(5, 7)}`;

// Villa di Giulia Verdi a Monza; il telefono sarà a circa 80 m.
const villa = { latitudine: 45.5845, longitudine: 9.2744 };
const vicinoAllaVilla = { latitude: villa.latitudine + 80 / 111_195, longitude: villa.longitudine };

const cataloghi = {
  attivita: [{ id: 1, nome: 'Tosatura prato' }, { id: 2, nome: 'Potatura siepi' }, { id: 3, nome: 'Irrigazione' }],
  attrezzature: [
    { id: 5, nome: 'Soffiatore', tipoCosto: 'Orario', unitaMisura: 'h' },
    { id: 9, nome: 'Conferimento verde', tipoCosto: 'Unitario', unitaMisura: 'viaggio' },
  ],
  mezzi: [{ id: 2, nome: 'Furgone Ducato', targa: 'AB123CD' }, { id: 3, nome: 'Pick-up', targa: null }],
  passoMinuti: 15,
  colleghi: [{ id: 11, nome: 'Marco', cognome: 'Rossi' }, { id: 12, nome: 'Ahmed', cognome: 'Ali' }],
};

const ind = (id: number, etichetta: string | null, via: string, coord: { latitudine: number; longitudine: number } | null) => ({
  id, etichetta, indirizzoCompleto: `${via}, 20900 Monza (MB)`, latitudine: coord?.latitudine ?? null, longitudine: coord?.longitudine ?? null,
  noteAccesso: null, predefinito: true,
});
const clienti = [
  { id: 12, nome: 'Giulia Verdi', indirizzi: [ind(41, 'Villa', 'Via Roma 12', villa)] },
  { id: 13, nome: 'Condominio Le Rose', indirizzi: [ind(50, null, 'Via Milano 2', { latitudine: 45.60, longitudine: 9.30 })] },
];

/** Ultima visita di Luca alla villa: Tosatura 3 h, Soffiatore 1 h, Furgone Ducato. */
const ultimaVisita = (attrezzature: { attrezzaturaId: number; nome: string; unitaMisura: string; quantita: number }[]) => ({
  id: 77, data: settimanaScorsa, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 12, 20900 Monza (MB)',
  indirizzoEtichetta: 'Villa', mezzoId: 2, mezzoNome: 'Furgone Ducato', kmManuali: null, note: 'Cancello verde', minutiTotali: 180,
  attivita: [{ tipoAttivitaId: 1, nome: 'Tosatura prato', minuti: 180, descrizione: null }], attrezzature, avvisi: [], colleghiIds: [],
});

const proposta = {
  id: 1, data: oggi, mittenteId: 10, mittente: 'Luca Bianchi', clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41,
  indirizzo: 'Via Roma 12, 20900 Monza (MB)', indirizzoEtichetta: 'Villa', minutiTotali: 180,
  attivita: [{ tipoAttivitaId: 1, nome: 'Tosatura prato', minuti: 180, descrizione: null }], confermabile: true,
};

async function accedi(page: Page) {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'luca@test.it', nomeVisualizzato: 'Luca', gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Operatore', registraOre: true }],
    },
  }));
}

interface Opzioni {
  suggerimenti?: object;
  ultima?: object | null;
  proposte?: object[];
}

/** API operatore simulata: `richieste` raccoglie metodo, percorso e corpo delle chiamate di scrittura. */
async function simulaApi(page: Page, o: Opzioni = {}) {
  const archivio: Record<string, unknown>[] = [];
  const proposte = [...(o.proposte ?? [])] as (typeof proposta)[];
  const scritture: { metodo: string; percorso: string; corpo: Record<string, unknown> | null }[] = [];
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const corpo = req.postData() ? (req.postDataJSON() as Record<string, unknown>) : null;
    if (req.method() !== 'GET') scritture.push({ metodo: req.method(), percorso, corpo });

    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 12, stato: 'Aperto', modificabile: true } });
    if (percorso === 'interventi/suggerimenti') {
      return r.fulfill({ json: o.suggerimenti ?? { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    }
    if (percorso === 'interventi/ultima-visita') {
      return o.ultima && url.searchParams.get('indirizzoClienteId') === '41' ? r.fulfill({ json: o.ultima }) : r.fulfill({ status: 204 });
    }
    if (percorso === 'interventi/copia-giornata') return r.fulfill({ status: 201, json: { creati: 2 } });
    if (percorso === 'interventi' && req.method() === 'GET') return r.fulfill({ json: archivio.filter((i) => i['data'] === url.searchParams.get('dal')) });
    if (percorso === 'interventi' && req.method() === 'POST') {
      const nuovo = { ...ultimaVisita([]), ...corpo, id: 100 + archivio.length, clienteNome: 'Giulia Verdi', avvisi: [] };
      archivio.push(nuovo);
      return r.fulfill({ status: 201, json: nuovo });
    }
    if (percorso === 'proposte') return r.fulfill({ json: proposte.filter((p) => p.data === (url.searchParams.get('data') ?? p.data)) });
    if (percorso === 'assenze') return r.fulfill({ json: [] });
    const azione = /^proposte\/(\d+)\/(conferma|ignora)$/.exec(percorso);
    if (azione) {
      proposte.splice(proposte.findIndex((p) => p.id === Number(azione[1])), 1);
      if (azione[2] === 'ignora') return r.fulfill({ status: 204 });
      const creato = { ...ultimaVisita([]), id: 200, data: oggi, mezzoId: null, mezzoNome: null, note: null };
      archivio.push(creato);
      return r.fulfill({ status: 201, json: creato });
    }
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });
  return { scritture };
}

test.describe('con la posizione del telefono', () => {
  test.use({ geolocation: vicinoAllaVilla, permissions: ['geolocation'] });

  test('intervento ripetitivo in meno di 5 interazioni: cliente vicino e "Come l\'ultima volta"', async ({ page }) => {
    await accedi(page);
    const { scritture } = await simulaApi(page, {
      ultima: ultimaVisita([{ attrezzaturaId: 5, nome: 'Soffiatore', unitaMisura: 'h', quantita: 1 }]),
    });
    await page.goto('/oggi');
    await expect(page.getByTestId('totale-ore')).toHaveText('0 h');

    let interazioni = 0;
    const tocca = async (testId: string) => { interazioni++; await page.getByTestId(testId).click(); };

    // Menu "+": Intervento o Assenza.
    await tocca('nuovo');
    await tocca('nuovo-intervento');
    // Cliente proposto dalla posizione (80 m dalla villa).
    await expect(page.getByTestId('vicino-a-te')).toContainText('Trovato vicino a te');
    await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi · Villa');

    await expect(page.getByTestId('come-ultima-volta')).toContainText(`Come l'ultima volta (${ggmm(settimanaScorsa)})`);
    await tocca('come-ultima-volta');
    await expect(page.getByTestId('durata').first()).toHaveText('3 h');
    await expect(page.getByTestId('campo-quantita').locator('input')).toHaveValue('1');
    await expect(page.getByTestId('mezzo-2')).toHaveClass(/segment-button-checked/);

    await tocca('salva');
    await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
    expect(interazioni).toBeLessThan(5);

    const post = scritture.find((s) => s.metodo === 'POST' && s.percorso === 'interventi')!.corpo;
    expect(post).toEqual({
      data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: 2, kmManuali: null, note: null,
      attivita: [{ tipoAttivitaId: 1, minuti: 180, descrizione: null }], attrezzature: [{ attrezzaturaId: 5, quantita: 1 }], colleghiIds: [],
      chiaveClient: expect.stringMatching(/^[0-9a-f-]{36}$/),
    });
  });

  test('per una data passata la posizione non si usa', async ({ page }) => {
    await accedi(page);
    await simulaApi(page);
    await page.goto(`/oggi/nuovo?data=${ieri}`);
    await expect(page.getByTestId('cerca-cliente')).toBeVisible();
    await expect(page.getByTestId('vicino-a-te')).toHaveCount(0);
    await expect(page.getByTestId('cliente-scelto')).toHaveCount(0);
  });
});

test('recenti, chip, voci non più disponibili e colleghi presenti', async ({ page }) => {
  await accedi(page);
  const { scritture } = await simulaApi(page, {
    suggerimenti: {
      indirizziRecenti: [{ clienteId: 13, indirizzoClienteId: 50, data: ieri }, { clienteId: 12, indirizzoClienteId: 41, data: settimanaScorsa }],
      attivitaFrequenti: [2], attrezzatureFrequenti: [9], ultimoMezzoId: 3,
    },
    // L'attrezzatura 99 nel frattempo è stata disattivata (non è più nei cataloghi).
    ultima: ultimaVisita([{ attrezzaturaId: 99, nome: 'Arieggiatore', unitaMisura: 'h', quantita: 2 }]),
  });
  await page.goto('/oggi/nuovo');

  // Senza posizione: i recenti in cima, dal più recente; il mezzo è l'ultimo usato secondo lo storico.
  await expect(page.getByTestId('recente')).toHaveCount(2);
  await expect(page.getByTestId('recente').first()).toContainText('Condominio Le Rose');
  await expect(page.getByTestId('mezzo-3')).toHaveClass(/segment-button-checked/);
  // Chip: prima i più usati, poi il catalogo.
  await expect(page.getByTestId('chip-attivita').locator('ion-chip').first()).toHaveText('Potatura siepi');
  await expect(page.getByTestId('chip-attrezzature').locator('ion-chip').first()).toHaveText('Conferimento verde');

  await page.getByTestId('recente').nth(1).click();
  await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi · Villa');
  await page.getByTestId('come-ultima-volta').click();
  await expect(page.getByTestId('voci-tolte')).toHaveText('1 voce non più disponibile è stata tolta');
  await expect(page.getByTestId('riga-attrezzatura')).toHaveCount(0);

  // Chip attività: nuova riga con la durata da scegliere; chip durata "2 h".
  await page.getByTestId('chip-attivita-2').click();
  await expect(page.getByTestId('riga-attivita')).toHaveCount(2);
  await expect(page.getByTestId('durata').nth(1)).toHaveText('—');
  await expect(page.getByTestId('salva')).toHaveAttribute('disabled');
  await page.getByTestId('chip-durate').nth(1).getByTestId('durata-120').click();
  await expect(page.getByTestId('durata').nth(1)).toHaveText('2 h');
  await page.getByTestId('chip-attrezzatura-9').click();
  await expect(page.getByTestId('campo-quantita').locator('input')).toHaveValue('1');

  // Con me c'erano…
  await page.getByTestId('collega-11').click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/oggi\?data=/);

  const post = scritture.find((s) => s.metodo === 'POST' && s.percorso === 'interventi')!.corpo!;
  expect(post['attivita']).toEqual([{ tipoAttivitaId: 1, minuti: 180, descrizione: null }, { tipoAttivitaId: 2, minuti: 120, descrizione: null }]);
  expect(post['attrezzature']).toEqual([{ attrezzaturaId: 9, quantita: 1 }]);
  expect(post['mezzoId']).toBe(2);
  expect(post['colleghiIds']).toEqual([11]);
});

test('proposte dei colleghi: conferma, modifica prima di confermare e ignora', async ({ page }) => {
  await accedi(page);
  const { scritture } = await simulaApi(page, {
    proposte: [proposta, { ...proposta, id: 2, clienteNome: 'Condominio Le Rose' }, { ...proposta, id: 3, mittente: 'Marco Rossi' }],
  });
  await page.goto('/oggi');
  await expect(page.getByTestId('card-proposta')).toHaveCount(3);
  await expect(page.getByTestId('card-proposta').first()).toContainText('Luca Bianchi ti ha indicato tra i presenti');

  // Conferma con un tocco.
  await page.getByTestId('card-proposta').first().getByTestId('conferma-proposta').click();
  await expect(page.getByTestId('card-proposta')).toHaveCount(2);
  await expect(page.getByTestId('card-intervento')).toHaveCount(1);

  // Ignora.
  await page.getByTestId('card-proposta').last().getByTestId('ignora-proposta').click();
  await expect(page.getByTestId('card-proposta')).toHaveCount(1);

  // Modifica: arrivato dopo, 2 h invece di 3.
  await page.getByTestId('modifica-proposta').click();
  await expect(page.getByTestId('nota-proposta')).toContainText('Proposta di Luca Bianchi');
  await expect(page.getByTestId('campo-mezzo')).toHaveCount(0);
  await page.getByTestId('durata-120').click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
  await expect(page.getByTestId('card-proposta')).toHaveCount(0);

  expect(scritture.map((s) => `${s.metodo} ${s.percorso}`)).toEqual(['POST proposte/1/conferma', 'POST proposte/3/ignora', 'POST proposte/2/conferma']);
  expect(scritture[0].corpo).toEqual({});
  expect(scritture[2].corpo).toEqual({ attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }] });
});

test('copia un altro giorno sulla giornata mostrata', async ({ page }) => {
  await accedi(page);
  const { scritture } = await simulaApi(page);
  await page.goto('/oggi');
  await page.getByTestId('menu-giornata').click();
  await page.getByTestId('copia-altro-giorno').click();
  await expect(page.locator('ion-alert')).toContainText('Copia su oggi');
  await page.locator('ion-alert input[type="date"]').fill(settimanaScorsa);
  await page.locator('ion-alert').getByRole('button', { name: 'Copia' }).click();
  await expect(page.locator('ion-toast')).toContainText('2 interventi copiati');
  expect(scritture.find((s) => s.percorso === 'interventi/copia-giornata')!.corpo).toEqual({ daData: settimanaScorsa, aData: oggi });
});

test('bozza automatica: il modulo sopravvive alla chiusura e si può riprendere o scartare', async ({ page }) => {
  await accedi(page);
  await simulaApi(page);
  await page.goto('/oggi/nuovo');
  await page.getByTestId('cerca-cliente').locator('input').fill('rose');
  await page.getByTestId('opzione-cliente').click();
  await page.getByTestId('durata-240').click();
  await expect(page.getByTestId('durata').first()).toHaveText('4 h');
  await page.waitForTimeout(800); // debounce della bozza

  await page.reload();
  await expect(page.locator('ion-alert')).toContainText('Riprendere l\'intervento non salvato?');
  await page.locator('ion-alert').getByRole('button', { name: 'Riprendi' }).click();
  await expect(page.getByTestId('cliente-scelto')).toContainText('Condominio Le Rose');
  await expect(page.getByTestId('durata').first()).toHaveText('4 h');

  await page.reload();
  await page.locator('ion-alert').getByRole('button', { name: 'Scarta' }).click();
  await expect(page.getByTestId('cerca-cliente')).toBeVisible();
  await page.reload();
  await expect(page.getByTestId('cerca-cliente')).toBeVisible();
  await expect(page.locator('ion-alert')).toHaveCount(0);
});
