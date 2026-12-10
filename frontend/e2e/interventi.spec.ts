import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const oggi = iso(new Date());

const cataloghi = {
  attivita: [{ id: 1, nome: 'Tosatura prato' }, { id: 2, nome: 'Potatura siepi' }],
  attrezzature: [
    { id: 5, nome: 'Tosaerba', tipoCosto: 'Orario', unitaMisura: 'h' },
    { id: 9, nome: 'Conferimento verde', tipoCosto: 'Unitario', unitaMisura: 'viaggio' },
  ],
  mezzi: [{ id: 2, nome: 'Furgone Ducato', targa: 'AB123CD' }],
  passoMinuti: 15,
};

const indirizzo = (id: number, etichetta: string | null, via: string, predefinito: boolean) => ({
  id, etichetta, indirizzoCompleto: `${via}, 20900 Monza (MB)`, latitudine: null, longitudine: null, noteAccesso: null, predefinito,
});
const clienti = [
  { id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo(41, 'Villa', 'Via Roma 12', true), indirizzo(42, 'Casa al mare', 'Via Lungomare 3', false)] },
  { id: 13, nome: 'Condominio Le Rose', indirizzi: [indirizzo(50, null, 'Via Milano 2', true)] },
];

type Corpo = Record<string, unknown> & {
  data: string; clienteId: number; indirizzoClienteId: number; mezzoId: number | null;
  attivita: { tipoAttivitaId: number; minuti: number; descrizione: string | null }[];
  attrezzature: { attrezzaturaId: number; quantita: number }[];
};

/** Intervento come lo restituirebbe l'API operatore, a partire dalla richiesta. */
function daRichiesta(id: number, c: Corpo) {
  const cliente = clienti.find((x) => x.id === c.clienteId)!;
  const ind = cliente.indirizzi.find((i) => i.id === c.indirizzoClienteId)!;
  const minuti = c.attivita.reduce((s, r) => s + r.minuti, 0);
  return {
    id, data: c.data, clienteId: c.clienteId, clienteNome: cliente.nome, indirizzoClienteId: ind.id, indirizzo: ind.indirizzoCompleto,
    indirizzoEtichetta: ind.etichetta, mezzoId: c.mezzoId, mezzoNome: c.mezzoId ? 'Furgone Ducato' : null,
    kmManuali: c['kmManuali'] ?? null, note: c['note'] ?? null, minutiTotali: minuti,
    attivita: c.attivita.map((r) => ({ ...r, nome: cataloghi.attivita.find((a) => a.id === r.tipoAttivitaId)!.nome })),
    attrezzature: c.attrezzature.map((u) => {
      const a = cataloghi.attrezzature.find((x) => x.id === u.attrezzaturaId)!;
      return { ...u, nome: a.nome, unitaMisura: a.unitaMisura };
    }),
    avvisi: minuti > 600 ? ['oltre-10-ore'] : [],
  };
}

async function accedi(page: Page, ruolo: 'Operatore' | 'Amministratore' = 'Operatore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'luca@test.it', nomeVisualizzato: 'Luca', gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo, registraOre: true }],
    },
  }));
}

/** API operatore simulata con un archivio in memoria; `richieste` raccoglie i corpi inviati. */
async function simulaApi(page: Page, opzioni: { iniziali?: ReturnType<typeof daRichiesta>[]; putStatus?: number } = {}) {
  const archivio = [...(opzioni.iniziali ?? [])];
  const richieste: { metodo: string; percorso: string; corpo: Corpo | null }[] = [];
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const corpo = req.postData() ? (req.postDataJSON() as Corpo) : null;
    richieste.push({ metodo: req.method(), percorso, corpo });

    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    // Stato del mese per Oggi e Storico: sempre modificabile in questi scenari.
    const periodo = /^periodi\/(\d+)\/(\d+)$/.exec(percorso);
    if (periodo) return r.fulfill({ json: { anno: Number(periodo[1]), mese: Number(periodo[2]), stato: 'Aperto', modificabile: true } });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    // Inserimento rapido: nessuno storico e nessuna proposta in questi scenari.
    if (percorso === 'interventi/suggerimenti') return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });
    if (percorso === 'proposte') return r.fulfill({ json: [] });
    // Nessuna assenza in questi scenari (le assenze hanno il loro spec).
    if (percorso === 'assenze') return r.fulfill({ json: [] });
    if (percorso === 'interventi' && req.method() === 'GET') {
      const dal = url.searchParams.get('dal')!;
      const al = url.searchParams.get('al')!;
      return r.fulfill({ json: archivio.filter((i) => i.data >= dal && i.data <= al) });
    }
    if (percorso === 'interventi' && req.method() === 'POST') {
      const nuovo = daRichiesta(100 + archivio.length, corpo!);
      archivio.push(nuovo);
      return r.fulfill({ status: 201, json: nuovo });
    }
    const m = /^interventi\/(\d+)$/.exec(percorso);
    if (m) {
      const n = archivio.findIndex((i) => i.id === Number(m[1]));
      if (req.method() === 'GET') return r.fulfill({ json: archivio[n] });
      if (req.method() === 'PUT') {
        if (opzioni.putStatus === 409) {
          return r.fulfill({ status: 409, contentType: 'application/problem+json', json: { status: 409, title: 'Il mese è chiuso alle modifiche' } });
        }
        archivio[n] = daRichiesta(archivio[n].id, corpo!);
        return r.fulfill({ json: archivio[n] });
      }
      if (req.method() === 'DELETE') {
        archivio.splice(n, 1);
        return r.fulfill({ status: 204 });
      }
    }
    if (percorso === 'interventi/riepilogo-mese') {
      const giorni = [...new Set(archivio.map((i) => i.data))].sort().map((data) => {
        const delGiorno = archivio.filter((i) => i.data === data);
        return { data, minuti: delGiorno.reduce((s, i) => s + i.minutiTotali, 0), clienti: [...new Set(delGiorno.map((i) => i.clienteNome))] };
      });
      return r.fulfill({ json: { giorni, minutiTotali: giorni.reduce((s, g) => s + g.minuti, 0) } });
    }
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });
  return { archivio, richieste };
}

/** Sceglie un'opzione da un ion-select con interfaccia action-sheet. */
async function scegli(page: Page, select: ReturnType<Page['getByTestId']>, testo: string) {
  await select.click();
  await page.locator('ion-action-sheet').getByRole('radio', { name: testo }).click();
  await expect(page.locator('ion-action-sheet')).toHaveCount(0);
}

test('Operatore registra da smartphone un intervento completo', async ({ page }) => {
  await accedi(page);
  const { richieste } = await simulaApi(page);

  await page.goto('/oggi');
  await expect(page.getByTestId('giorno')).toHaveText('Oggi');
  await expect(page.getByTestId('totale-ore')).toHaveText('0 h');
  await expect(page.getByTestId('giorno-successivo')).toHaveAttribute('disabled');
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();

  // 1. Cliente: ricerca senza accenti/maiuscole; si preseleziona l'indirizzo predefinito.
  await page.getByTestId('cerca-cliente').locator('input').fill('VERDI');
  await expect(page.getByTestId('opzione-cliente')).toHaveCount(1);
  await page.getByTestId('opzione-cliente').click();
  await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi');
  await expect(page.getByTestId('campo-indirizzo')).toContainText('Villa');

  // 2. Attività: la prima riga parte da 1 h; + aggiunge un passo di 15 minuti.
  const durate = page.getByTestId('durata');
  await expect(durate.first()).toHaveText('1 h');
  for (let n = 0; n < 4; n++) await page.getByTestId('piu').first().click();
  await expect(durate.first()).toHaveText('2 h');
  await page.getByTestId('aggiungi-attivita').click();
  await scegli(page, page.getByTestId('campo-attivita').nth(1), 'Potatura siepi');
  await page.getByTestId('piu').nth(1).click();
  await page.getByTestId('piu').nth(1).click();
  await page.getByTestId('meno').nth(1).click();
  await page.getByTestId('piu').nth(1).click();
  await expect(durate.nth(1)).toHaveText('1 h 30');

  // 3. Attrezzature: per quelle orarie si propone il totale delle attività (3,5 h).
  await scegli(page, page.getByTestId('aggiungi-attrezzatura'), 'Tosaerba');
  await expect(page.getByTestId('campo-quantita').first().locator('input')).toHaveValue('3.5');
  await scegli(page, page.getByTestId('aggiungi-attrezzatura'), 'Conferimento verde');
  await expect(page.getByTestId('campo-quantita').nth(1).locator('input')).toHaveValue('1');

  // 4. Mezzo: va scelto (prima volta, nessun mezzo ricordato).
  await expect(page.getByTestId('salva')).toHaveAttribute('disabled');
  await page.getByTestId('mezzo-2').click();

  // 5. Altro: chiusa di default.
  await expect(page.getByTestId('campo-note')).toBeHidden();
  await page.getByTestId('sezione-altro').click();
  await page.getByTestId('campo-note').locator('textarea').fill('Siepe lato strada');

  await expect(page.getByTestId('salva')).toBeInViewport();
  await page.getByTestId('salva').click();

  // Ritorno alla scheda Oggi con il totale aggiornato.
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
  await expect(page.getByTestId('card-intervento')).toHaveCount(1);
  await expect(page.getByTestId('card-intervento')).toContainText('Giulia Verdi');
  await expect(page.getByTestId('card-intervento')).toContainText('Tosatura prato 2 h');
  await expect(page.getByTestId('card-intervento')).toContainText('Potatura siepi 1 h 30');
  await expect(page.getByTestId('totale-ore')).toHaveText('3 h 30');

  const post = richieste.find((r) => r.metodo === 'POST')!.corpo!;
  expect(post).toEqual({
    data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: 2, kmManuali: null, note: 'Siepe lato strada',
    attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }, { tipoAttivitaId: 2, minuti: 90, descrizione: null }],
    attrezzature: [{ attrezzaturaId: 5, quantita: 3.5 }, { attrezzaturaId: 9, quantita: 1 }], colleghiIds: [],
    chiaveClient: expect.stringMatching(/^[0-9a-f-]{36}$/),
  });

  // Il prossimo intervento propone l'ultimo mezzo usato.
  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuovo-intervento').click();
  await expect(page.getByTestId('mezzo-2')).toHaveClass(/segment-button-checked/);
});

test('Modifica bloccata dal mese chiuso (409) ed eliminazione con conferma', async ({ page }) => {
  const esistente = daRichiesta(7, {
    data: oggi, clienteId: 13, indirizzoClienteId: 50, mezzoId: null,
    attivita: [{ tipoAttivitaId: 1, minuti: 60, descrizione: null }], attrezzature: [],
  });
  await accedi(page);
  const { richieste } = await simulaApi(page, { iniziali: [esistente], putStatus: 409 });

  await page.goto('/oggi');
  await page.getByTestId('card-intervento').click();
  await expect(page.getByTestId('cliente-scelto')).toContainText('Condominio Le Rose');
  await expect(page.getByTestId('mezzo-nessuno')).toHaveClass(/segment-button-checked/);
  await page.getByTestId('piu').first().click();
  await page.getByTestId('salva').click();

  await expect(page.locator('ion-alert')).toContainText('Il mese è chiuso alle modifiche');
  await page.locator('ion-alert').getByRole('button', { name: 'OK' }).click();
  await expect(page.getByTestId('errore')).toHaveText('Il mese è chiuso alle modifiche');
  expect(richieste.find((r) => r.metodo === 'PUT')!.corpo!.attivita[0].minuti).toBe(75);

  await page.getByTestId('elimina').click();
  await page.locator('ion-alert').getByRole('button', { name: 'Elimina' }).click();
  await expect(page).toHaveURL(/\/oggi\?data=/);
  await expect(page.getByTestId('card-intervento')).toHaveCount(0);
  expect(richieste.some((r) => r.metodo === 'DELETE' && r.percorso === 'interventi/7')).toBe(true);
});

test('Storico: ore per giorno nel calendario e apertura della giornata', async ({ page }) => {
  const i = daRichiesta(3, {
    data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: 2,
    attivita: [{ tipoAttivitaId: 1, minuti: 150, descrizione: null }], attrezzature: [],
  });
  await accedi(page);
  await simulaApi(page, { iniziali: [i] });

  await page.goto('/storico');
  await expect(page.getByTestId('totale-mese')).toHaveText('2 h 30');
  const cella = page.getByTestId(`giorno-${new Date().getDate()}`);
  await expect(cella).toContainText('2 h 30');
  await expect(page.getByTestId('giorno-lavorato')).toContainText('Giulia Verdi');
  await expect(page.getByTestId('mese-successivo')).toHaveAttribute('disabled');

  await cella.click();
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
  await expect(page.getByTestId('card-intervento')).toHaveCount(1);
});

test('Amministratore: interventi del mese con importi, anomalie e filtri', async ({ page }) => {
  const adm = (id: number, extra: Record<string, unknown>) => ({
    ...daRichiesta(id, { data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: 2, attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }], attrezzature: [] }),
    dipendenteId: 10, dipendenteNome: 'Luca Bianchi', kmTrasferta: 24.8, costoKmApplicato: 0.45, distanzaMancante: false,
    importoManodopera: 64, importoAttrezzature: 0, importoTrasferta: 11.16, importoTotale: 75.16, creatoDaId: 10, modificatoDaId: 10,
    modificatoIl: '2026-12-01T10:00:00Z',
    attivita: [{ tipoAttivitaId: 1, nome: 'Tosatura prato', minuti: 120, descrizione: null, tariffaApplicata: 32, importo: 64 }],
    attrezzature: [], ...extra,
  });
  const elementi = [adm(1, {}), adm(2, { clienteId: 13, clienteNome: 'Condominio Le Rose', distanzaMancante: true, kmTrasferta: null, importoTrasferta: 0, importoTotale: 64 })];
  const filtri: URLSearchParams[] = [];

  await accedi(page, 'Amministratore');
  await page.route('**/api/v1/aziende/1/admin/**', (r) => {
    const url = new URL(r.request().url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/admin/', '');
    if (percorso === 'dipendenti') return r.fulfill({ json: [{ id: 10, nome: 'Luca', cognome: 'Bianchi', email: 'luca@test.it', ruolo: 'Operatore', registraOre: true, costoOrario: 32, costoInternoOrario: null, attivo: true, collegato: true }] });
    if (percorso === 'clienti') return r.fulfill({ json: clienti.map((c) => ({ id: c.id, nome: c.nome, tipo: 'Privato', indirizzi: [] })) });
    if (percorso === 'interventi') {
      filtri.push(url.searchParams);
      const cliente = Number(url.searchParams.get('clienteId') ?? 0);
      const sel = elementi.filter((e) => !cliente || e.clienteId === cliente);
      const totale = sel.reduce((s, e) => s + e.importoTotale, 0);
      return r.fulfill({
        json: {
          elementi: sel, pagina: 1, perPagina: 50,
          totali: { interventi: sel.length, minuti: 240, manodopera: 128, attrezzature: 0, trasferta: 11.16, totale, anomalie: sel.filter((e) => e.distanzaMancante).length },
        },
      });
    }
    return r.fulfill({ status: 404, json: {} });
  });

  await page.goto('/mese/interventi');
  await expect(page.getByTestId('riga-intervento')).toHaveCount(2);
  await expect(page.getByTestId('totale-importo')).toHaveText(/139,16\s*€/);
  await expect(page.getByTestId('badge-distanza-mancante')).toHaveCount(1);
  await expect(page.getByTestId('riga-intervento').first().getByTestId('importo')).toHaveText(/75,16\s*€/);

  await page.getByTestId('riga-intervento').first().click();
  await expect(page.getByTestId('dettaglio')).toContainText('Tosatura prato 2 h × 32,00 €/h = 64,00 €');

  await page.getByTestId('filtro-cliente').click();
  await page.locator('ion-popover').getByText('Giulia Verdi').click();
  await expect(page.getByTestId('riga-intervento')).toHaveCount(1);
  expect(filtri.at(-1)!.get('clienteId')).toBe('12');
  expect(filtri.at(-1)!.get('mese')).toBe(String(new Date().getMonth() + 1));
});
