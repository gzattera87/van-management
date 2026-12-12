import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 390, height: 844 } });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const oggi = iso(new Date());

async function accedi(page: Page, ruolo: 'Operatore' | 'Amministratore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'luca@test.it', nomeVisualizzato: 'Luca', gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo, registraOre: true }],
    },
  }));
}

type Assenza = { id: number; dipendenteId: number; dipendenteNome: string; data: string; tipo: string; giornataIntera: boolean; minuti: number | null; note: string | null };

/** API operatore simulata: un cliente, nessun intervento, assenze in memoria; `scritture` raccoglie le POST/PUT/DELETE. */
async function simulaApi(page: Page) {
  const assenze: Assenza[] = [];
  const scritture: { metodo: string; percorso: string; corpo: Record<string, unknown> | null }[] = [];
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const corpo = req.postData() ? (req.postDataJSON() as Record<string, unknown>) : null;
    if (req.method() !== 'GET') scritture.push({ metodo: req.method(), percorso, corpo });

    if (percorso === 'cataloghi') return r.fulfill({ json: { attivita: [], attrezzature: [], mezzi: [], passoMinuti: 15 } });
    if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 12, stato: 'Aperto', modificabile: true } });
    // Anche le letture della sincronizzazione offline (un 404 sotto /aziende riporta alla home).
    if (percorso === 'proposte' || percorso === 'interventi') return r.fulfill({ json: [] });
    if (percorso === 'clienti') {
      const indirizzo = { id: 41, etichetta: null, indirizzoCompleto: 'Via Roma 1, Torino', latitudine: null, longitudine: null, noteAccesso: null, predefinito: true };
      return r.fulfill({ json: [{ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo] }] });
    }
    // Letture del modulo di intervento, la scheda su cui si apre il "+".
    if (percorso === 'interventi/suggerimenti') return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });
    if (percorso === 'interventi/riepilogo-mese') return r.fulfill({ json: { giorni: [], minutiTotali: 0 } });
    if (percorso === 'assenze' && req.method() === 'GET') {
      const [dal, al] = [url.searchParams.get('dal')!, url.searchParams.get('al')!];
      return r.fulfill({ json: assenze.filter((a) => a.data >= dal && a.data <= al) });
    }
    if (percorso === 'assenze' && req.method() === 'POST') {
      const c = corpo as { dal: string; al: string | null; tipo: string; giornataIntera: boolean; minuti: number | null; note: string | null };
      // Un'assenza per giorno dell'intervallo (qui senza escludere i festivi, che è compito del server).
      const nuove: Assenza[] = [];
      for (const g = new Date(`${c.dal}T12:00`); iso(g) <= (c.al ?? c.dal); g.setDate(g.getDate() + 1)) {
        nuove.push({ id: 100 + assenze.length + nuove.length, dipendenteId: 10, dipendenteNome: 'Luca', data: iso(g), tipo: c.tipo, giornataIntera: c.giornataIntera, minuti: c.minuti, note: c.note });
      }
      assenze.push(...nuove);
      return r.fulfill({ status: 201, json: nuove });
    }
    const id = /^assenze\/(\d+)$/.exec(percorso);
    if (id && req.method() === 'DELETE') {
      assenze.splice(assenze.findIndex((a) => a.id === Number(id[1])), 1);
      return r.fulfill({ status: 204 });
    }
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });
  return { scritture };
}

test('Operatore registra un giorno di maltempo dal "+"', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  await page.goto('/oggi');
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();

  await page.getByTestId('nuovo').click();
  await page.getByTestId('scheda-assenza').click();
  await page.getByTestId('tipo-Maltempo').click();
  await page.getByTestId('salva-assenza').click();
  await expect(page).toHaveURL(new RegExp(`/oggi\\?data=${oggi}$`));
  await expect(page.locator('ion-toast')).toContainText('Maltempo · giornata intera registrata');

  // Card in testa alla giornata e nessun avviso di giornata vuota.
  await expect(page.getByTestId('card-assenza')).toContainText('Maltempo');
  await expect(page.getByTestId('card-assenza')).toContainText('Giornata intera');
  await expect(page.getByTestId('giornata-vuota')).toHaveCount(0);
  expect(scritture[0]).toEqual({
    metodo: 'POST', percorso: 'assenze',
    corpo: { dal: oggi, al: null, tipo: 'Maltempo', giornataIntera: true, minuti: null, note: null },
  });

  // Nello Storico il giorno è colorato per tipo, con la legenda.
  await page.goto('/storico');
  await expect(page.getByTestId(`giorno-${new Date().getDate()}`)).toHaveAttribute('data-assenza', 'Maltempo');
  await expect(page.getByTestId('legenda-assenze')).toContainText('Maltempo');
});

test('Ferie di più giorni dalla scheda "Ferie o permessi"', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  const fine = new Date();
  fine.setDate(fine.getDate() + 2);
  await page.goto('/oggi');

  await page.getByTestId('nuovo').click();
  await page.getByTestId('scheda-assenza').click();
  await page.getByTestId('campo-al').locator('input').fill(iso(fine));
  await page.getByTestId('salva-assenza').click();

  await expect(page.locator('ion-toast')).toContainText('3 giorni di ferie registrati');
  await expect(page.getByTestId('card-assenza')).toContainText('Ferie');
  expect(scritture[0].corpo).toMatchObject({ dal: oggi, al: iso(fine), tipo: 'Ferie' });
});

test('Ferie future: avanti fino a lunedì prossimo, "+", giornata intera fino a venerdì, poi lo Storico', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  const adesso = new Date();
  const lunedi = new Date(adesso);
  do lunedi.setDate(lunedi.getDate() + 1); while (lunedi.getDay() !== 1);
  const venerdi = new Date(lunedi);
  venerdi.setDate(venerdi.getDate() + 4);
  const giorniAvanti = Math.round((lunedi.getTime() - new Date(iso(adesso) + 'T12:00').getTime()) / 86_400_000);
  const urlLunedi = new RegExp('/oggi\\?data=' + iso(lunedi) + '$');
  await page.goto('/oggi');

  // "Giorno successivo" è sempre abilitato: si arriva a lunedì un giorno alla volta.
  for (let i = 0; i < giorniAvanti; i++) await page.getByTestId('giorno-successivo').click();
  await expect(page).toHaveURL(urlLunedi);
  await expect(page.getByTestId('torna-a-oggi')).toBeVisible();
  await expect(page.getByTestId('totale-ore')).toHaveCount(0);

  // Il "+" apre direttamente il modulo di assenza, senza la scheda "Attività".
  await page.getByTestId('nuovo').click();
  await expect(page.getByTestId('scheda-attivita')).toHaveCount(0);
  await page.getByTestId('campo-al').locator('input').fill(iso(venerdi));
  await page.getByTestId('salva-assenza').click();

  await expect(page.locator('ion-toast')).toContainText('5 giorni di ferie registrati');
  await expect(page).toHaveURL(urlLunedi);
  await expect(page.getByTestId('card-assenza')).toContainText('Ferie');
  expect(scritture[0].corpo).toMatchObject({ dal: iso(lunedi), al: iso(venerdi), tipo: 'Ferie', giornataIntera: true });

  // Nello Storico del mese i giorni sono colorati (si va avanti se lunedì cade nel mese successivo).
  await page.goto('/storico');
  if (lunedi.getMonth() !== adesso.getMonth()) await page.getByTestId('mese-successivo').click();
  await expect(page.getByTestId('giorno-' + lunedi.getDate())).toHaveAttribute('data-assenza', 'Ferie');
  if (venerdi.getMonth() === lunedi.getMonth()) {
    await expect(page.getByTestId('giorno-' + venerdi.getDate())).toHaveAttribute('data-assenza', 'Ferie');
  }
  await expect(page.getByTestId('legenda-assenze')).toContainText('Ferie');
});

test('Permesso a ore con il passo delle durate', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  await page.goto('/oggi');

  await page.getByTestId('nuovo').click();
  await page.getByTestId('scheda-assenza').click();
  await page.getByTestId('tipo-Permesso').click();
  await page.getByTestId('campo-giornata-intera').click();
  await expect(page.getByTestId('durata-assenza')).toHaveText('2 h');
  await page.getByTestId('piu').click();
  await expect(page.getByTestId('durata-assenza')).toHaveText('2 h 15');
  await page.getByTestId('campo-note').locator('input').fill('Dentista');
  await page.getByTestId('salva-assenza').click();

  await expect(page.getByTestId('card-assenza')).toContainText('Permesso');
  await expect(page.getByTestId('card-assenza')).toContainText('2 h 15 · Dentista');
  // Un permesso a ore non copre la giornata.
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();
  expect(scritture[0].corpo).toMatchObject({ tipo: 'Permesso', giornataIntera: false, minuti: 135, note: 'Dentista' });

  // Si riapre dalla card e si elimina.
  await page.getByTestId('card-assenza').click();
  await page.getByTestId('elimina-assenza').click();
  await page.locator('ion-alert').getByRole('button', { name: 'Elimina' }).click();
  await expect(page.getByTestId('card-assenza')).toHaveCount(0);
  expect(scritture.at(-1)).toMatchObject({ metodo: 'DELETE', percorso: 'assenze/100' });
});

test('Passando a "Ferie o permessi" e tornando ad "Attività" i dati restano', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  await page.goto('/oggi');

  await page.getByTestId('nuovo').click();
  await page.getByTestId('opzione-cliente').click();
  await page.getByTestId('scheda-assenza').click();
  await expect(page.getByTestId('giorno-assenza')).toBeVisible();
  await expect(page.getByTestId('cliente-scelto')).toHaveCount(0);
  await page.getByTestId('scheda-attivita').click();

  await expect(page.getByTestId('cliente-scelto')).toContainText('Giulia Verdi');
  await expect(page.getByTestId('salva')).toBeVisible();
  expect(scritture).toEqual([]);
});

test('Amministratore: tab Ore della scheda Mese ed export per le paghe', async ({ page }) => {
  await accedi(page, 'Amministratore');
  const giorni = Array.from({ length: 30 }, (_, i) => {
    const d = `2026-11-${String(i + 1).padStart(2, '0')}`;
    const dow = new Date(2026, 10, i + 1).getDay();
    return { data: d, lavorativo: dow !== 0 && dow !== 6 };
  });
  const tutti = (minuti: Record<string, number>) => ['Ferie', 'Permesso', 'Malattia', 'Maltempo', 'Infortunio', 'Altro']
    .map((tipo) => ({ tipo, minuti: minuti[tipo] ?? 0 }));
  const celle = (lavorati: number, assenza?: { giorno: number; tipo: string; minuti: number }) => giorni.map((g, n) => ({
    data: g.data, minutiLavorati: g.lavorativo && n !== (assenza?.giorno ?? -1) ? lavorati : 0,
    assenze: assenza && n === assenza.giorno ? [{ tipo: assenza.tipo, minuti: assenza.minuti }] : [],
  }));
  const prospetto = {
    anno: 2026, mese: 11, oreGiornata: 8, giorni,
    dipendenti: [
      { id: 10, nome: 'Luca Bianchi', celle: celle(480, { giorno: 2, tipo: 'Maltempo', minuti: 480 }), totali: { minutiLavorati: 9600, assenze: tutti({ Maltempo: 480 }), minutiTotali: 10080 } },
      { id: 11, nome: 'Marco Rossi', celle: celle(240), totali: { minutiLavorati: 5040, assenze: tutti({}), minutiTotali: 5040 } },
    ],
    totaliGiorni: giorni.map(() => ({ minutiLavorati: 0, assenze: tutti({}), minutiTotali: 0 })),
    totali: { minutiLavorati: 14640, assenze: tutti({ Maltempo: 480 }), minutiTotali: 15120 },
  };
  await page.route('**/api/v1/aziende/1/**', (r: Route) => {
    const percorso = new URL(r.request().url()).pathname.replace('/api/v1/aziende/1/', '');
    if (percorso === 'cataloghi') return r.fulfill({ json: { attivita: [], attrezzature: [], mezzi: [], passoMinuti: 15 } });
    if (percorso === 'clienti' || percorso === 'interventi') return r.fulfill({ json: [] });
    if (percorso === 'admin/periodi') {
      return r.fulfill({ json: Array.from({ length: 12 }, (_, i) => ({ mese: i + 1, stato: 'Aperto', interventi: 0, minuti: 0, imponibile: 0, clientiDaFatturare: 0, clientiTotaleCambiato: 0 })) });
    }
    if (percorso === 'admin/periodi/2026/11') {
      return r.fulfill({ json: { anno: 2026, mese: 11, stato: 'Aperto', chiusoIl: null, registro: [], kpi: { interventi: 0, minuti: 0, clienti: 0, dipendenti: 0, imponibile: 0 }, anomalie: [], anomalieIgnorate: 0, clientiFatturati: 0, clientiDaFatturare: 0 } });
    }
    if (percorso === 'admin/periodi/2026/11/clienti') return r.fulfill({ json: { anno: 2026, mese: 11, stato: 'Aperto', clienti: [], minuti: 0, imponibile: 0, iva: 0, totale: 0 } });
    if (percorso === 'admin/prospetto-ore') return r.fulfill({ json: prospetto });
    if (percorso === 'admin/prospetto-ore/excel') {
      return r.fulfill({
        status: 200, body: 'xlsx',
        headers: {
          'content-type': 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
          'content-disposition': 'attachment; filename=Ore_2026-11.xlsx; filename*=UTF-8\'\'Ore_2026-11.xlsx',
          'access-control-expose-headers': 'Content-Disposition',
        },
      });
    }
    if (percorso === 'agenda') return r.fulfill({ json: [] });
    return r.fulfill({ status: 404, json: {} });
  });

  await page.goto('/mese?anno=2026&mese=11');
  await expect(page.getByTestId('card-stato')).toBeVisible();
  await page.getByTestId('vista-ore').click();
  await expect(page).toHaveURL(/vista=ore/);
  await expect(page.getByTestId('riga-prospetto')).toHaveCount(2);
  await expect(page.getByTestId('riga-prospetto').first()).toContainText('Luca Bianchi');
  await expect(page.getByTestId('riga-prospetto').first()).toContainText('T 8');
  await expect(page.getByTestId('totale-dipendente').first()).toHaveText('168');
  await expect(page.getByTestId('totale-lavorate')).toHaveText('244');
  await expect(page.getByTestId('card-stato')).toHaveCount(0);

  const download = page.waitForEvent('download');
  await page.getByTestId('esporta-paghe').click();
  expect((await download).suggestedFilename()).toBe('Ore_2026-11.xlsx');
});
