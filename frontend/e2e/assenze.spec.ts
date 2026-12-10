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

/** API operatore simulata: nessun intervento, assenze in memoria; `scritture` raccoglie le POST/PUT/DELETE. */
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
    if (percorso === 'proposte' || percorso === 'interventi' || percorso === 'clienti') return r.fulfill({ json: [] });
    if (percorso === 'interventi/riepilogo-mese') return r.fulfill({ json: { giorni: [], minutiTotali: 0 } });
    if (percorso === 'assenze' && req.method() === 'GET') {
      const [dal, al] = [url.searchParams.get('dal')!, url.searchParams.get('al')!];
      return r.fulfill({ json: assenze.filter((a) => a.data >= dal && a.data <= al) });
    }
    if (percorso === 'assenze' && req.method() === 'POST') {
      const c = corpo as { dal: string; tipo: string; giornataIntera: boolean; minuti: number | null; note: string | null };
      const nuova = { id: 100 + assenze.length, dipendenteId: 10, dipendenteNome: 'Luca', data: c.dal, tipo: c.tipo, giornataIntera: c.giornataIntera, minuti: c.minuti, note: c.note };
      assenze.push(nuova);
      return r.fulfill({ status: 201, json: [nuova] });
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

test('Operatore registra un giorno di maltempo dal menu "+"', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  await page.goto('/oggi');
  await expect(page.getByTestId('giornata-vuota')).toBeVisible();

  await page.getByTestId('nuovo').click();
  await expect(page.getByTestId('nuovo-intervento')).toBeVisible();
  await page.getByTestId('nuova-assenza').click();
  await page.getByTestId('tipo-Maltempo').click();
  await page.getByTestId('salva-assenza').click();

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

test('Permesso a ore con il passo delle durate', async ({ page }) => {
  await accedi(page, 'Operatore');
  const { scritture } = await simulaApi(page);
  await page.goto('/oggi');

  await page.getByTestId('nuovo').click();
  await page.getByTestId('nuova-assenza').click();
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
