import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

const FORNITORE = { id: 41, nomeCompleto: 'Neri Impianti' };
const LUCA = {
  id: 2,
  nome: 'Luca',
  cognome: 'Verdi',
  email: 'l@test.it',
  ruolo: 'Operatore',
  registraOre: true,
  attivo: true,
  collegato: true,
  oreGiornata: 8,
  rapporto: 'Dipendente',
  soggettoId: null as number | null,
  soggetto: null as string | null,
};
type Persona = typeof LUCA;

const commessa = {
  id: 5,
  anno: 2027,
  numero: 7,
  tipo: 'Intervento',
  stato: 'InLavorazione',
  soggettoId: 1,
  soggetto: 'Riva Marco',
  cliente: 'Riva Marco',
  veicoloId: null,
  veicolo: null,
  preventivoId: null,
  preventivo: null,
  titolo: 'Camper Rossi',
  arrivoPrevisto: null,
  consegnaPrevista: null,
  arrivatoIl: null,
  consegnatoIl: null,
  kmArrivo: null,
  noteInterne: null,
  noteOfficina: null,
  motivoAnnullo: null,
  costoPreventivato: 0,
  ricavoPrevisto: 0,
  costoBudget: 0,
  margine: 0,
  costoParziale: false,
  vociSenzaCosto: [],
  totaleAcconti: 0,
  saldo: 0,
  confermaArchiviata: false,
  xmin: 1,
  voci: [],
  fasi: [],
  fasiFatte: 0,
  fasiTotali: 0,
  acconti: [],
  varianti: [],
};

const TARIFFA = 28;

/** API simulata con stato; `chi.collaboratore` decide chi ha fatto l'accesso al prossimo caricamento. */
async function prepara(page: Page, chi: { collaboratore: boolean }, persone: Persona[] = [{ ...LUCA }]) {
  const stato = {
    minuti: 0,
    costi: [] as Record<string, unknown>[],
    assenze: [] as Record<string, unknown>[],
    filtri: [] as (string | null)[],
  };
  const aCorpo = () => stato.costi.reduce((s, c) => s + (c['importo'] as number), 0);
  const aOre = () => (stato.costi.length ? 0 : (stato.minuti / 60) * TARIFFA);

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
            dipendenteId: chi.collaboratore ? 9 : 10,
            ruolo: chi.collaboratore ? 'Operatore' : 'Amministratore',
            registraOre: chi.collaboratore,
            collaboratore: chi.collaboratore,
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
    const scrittura = req.method() === 'POST';

    if (percorso === 'admin/dipendenti') {
      if (scrittura) {
        const p = { ...LUCA, collegato: false, ...(req.postDataJSON() as Partial<Persona>), id: 9 };
        p.soggetto = p.soggettoId ? FORNITORE.nomeCompleto : null;
        persone.push(p);
        return r.fulfill({ status: 201, json: p });
      }
      const rapporto = url.searchParams.get('rapporto');
      stato.filtri.push(rapporto);
      const elementi = persone.filter((p) => !rapporto || p.rapporto === rapporto);
      return r.fulfill({ json: { elementi, totale: elementi.length } });
    }
    if (percorso === 'admin/dipendenti/9') return r.fulfill({ json: persone.find((p) => p.id === 9) });
    if (percorso === 'admin/dipendenti/9/costi') return r.fulfill({ json: [] });
    if (percorso === 'admin/dipendenti/9/invito') return r.fulfill({ status: 204 });
    if (percorso === 'gestione/dipendenti/nomi') return r.fulfill({ json: persone });
    if (percorso === 'gestione/soggetti') return r.fulfill({ json: { elementi: [FORNITORE], totale: 1 } });

    if (percorso === 'ore/commesse') {
      return r.fulfill({ json: { passoMinuti: 15, commesse: [{ ...commessa, fasi: [] }] } });
    }
    if (percorso === 'ore') {
      if (!scrittura) return r.fulfill({ json: [] });
      stato.minuti += (req.postDataJSON() as { minuti: number }).minuti;
      return r.fulfill({ status: 201, json: { id: 1, avvisi: [] } });
    }
    if (percorso === 'assenze') {
      if (scrittura) {
        const a = req.postDataJSON() as Record<string, unknown>;
        stato.assenze.push({ ...a, id: stato.assenze.length + 1, dipendenteId: 9, data: a['dal'] });
      }
      return r.fulfill({ json: stato.assenze });
    }

    if (percorso === 'gestione/commesse/5') return r.fulfill({ json: commessa });
    if (percorso === 'gestione/commesse/5/ore') {
      return r.fulfill({ json: { minuti: stato.minuti, fasi: [], persone: [], righe: [] } });
    }
    if (percorso === 'gestione/commesse/5/costi') {
      if (!scrittura) return r.fulfill({ json: stato.costi });
      const costo = {
        ...(req.postDataJSON() as Record<string, unknown>),
        id: 1,
        fornitoreId: FORNITORE.id,
        fornitore: FORNITORE.nomeCompleto,
        collaboratore: 'Paolo Neri',
      };
      stato.costi.push(costo);
      return r.fulfill({ status: 201, json: costo });
    }
    if (percorso === 'admin/commesse/5/consuntivo') {
      const vuoti = { manodopera: 0, materiali: 0, altro: 0, totale: 0 };
      return r.fulfill({
        json: {
          commessaId: 5,
          stima: false,
          conPreventivo: false,
          ricavo: 0,
          origineRicavo: 'DaFatturare',
          previsto: vuoti,
          effettivo: { manodopera: aOre(), materiali: 0, altro: aCorpo(), totale: aOre() + aCorpo() },
          marginePrevisto: null,
          margine: 0,
          minutiPrevisti: 0,
          minuti: stato.minuti,
          minutiACorpo: stato.costi.length ? stato.minuti : 0,
          parziale: false,
          mancanze: [],
          residuo: 0,
          chiuso: false,
          chiusoIl: null,
          chiusoDa: null,
          motivoRiapertura: null,
          articoli: [],
          lavorazioni: [],
        },
      });
    }
    if (percorso === 'admin/collaboratori/riepilogo') {
      const maturato = aOre() + aCorpo();
      return r.fulfill({
        json: {
          dal: url.searchParams.get('dal'),
          al: url.searchParams.get('al'),
          righe: [
            {
              soggettoId: FORNITORE.id,
              fornitore: FORNITORE.nomeCompleto,
              persone: [
                {
                  dipendenteId: 9,
                  nome: 'Paolo Neri',
                  minutiAOre: stato.costi.length ? 0 : stato.minuti,
                  minutiACorpo: stato.costi.length ? stato.minuti : 0,
                  minutiSenzaTariffa: 0,
                },
              ],
              aOre: aOre(),
              aCorpo: aCorpo(),
              maturato,
              fatturato: 500,
              differenza: maturato - 500,
              parziale: false,
            },
          ],
        },
      });
    }
    if (percorso === 'admin/stipendi') {
      const righe = persone
        .filter((p) => p.rapporto === 'Dipendente')
        .map((p) => ({ dipendenteId: p.id, nome: p.nome, cognome: p.cognome, attivo: true, compensi: [] }));
      return r.fulfill({ json: { anno: 2027, mese: 3, righe } });
    }
    // Le altre sezioni delle pagine non interessano: non 404, che farebbe ricaricare i permessi e cambiare pagina.
    return r.fulfill({ status: 500 });
  });
  return stato;
}

const PAOLO: Persona = {
  ...LUCA,
  id: 9,
  nome: 'Paolo',
  cognome: 'Neri',
  rapporto: 'Collaboratore',
  soggettoId: FORNITORE.id,
  soggetto: FORNITORE.nomeCompleto,
};

test('L’elenco delle persone si filtra per rapporto', async ({ page }) => {
  const stato = await prepara(page, { collaboratore: false }, [LUCA, PAOLO]);
  await page.goto('/gestione/dipendenti');
  await expect(page.getByTestId('menu-dipendenti')).toHaveText('Dipendenti e collaboratori');
  await expect(page.getByTestId('riga')).toHaveCount(2);

  await page.getByTestId('filtro-rapporto').click();
  await page.locator('ion-popover').getByText('Collaboratori', { exact: true }).click();

  await expect(page).toHaveURL(/rapporto=Collaboratore/);
  await expect(page.getByTestId('riga')).toHaveCount(1);
  await expect(page.getByTestId('riga')).toContainText('Collaboratore · Neri Impianti');
  expect(stato.filtri.at(-1)).toBe('Collaboratore');
});

test('Collaboratore creato, ore, compenso a corpo, consuntivo e riepilogo; negli stipendi non c’è', async ({
  page,
}) => {
  const chi = { collaboratore: false };
  const persone = [{ ...LUCA }];
  const stato = await prepara(page, chi, persone);

  await page.goto('/gestione/dipendenti/nuovo');
  await page.getByTestId('campo-rapporto').click();
  await page.locator('ion-popover').getByText('Collaboratore (partita IVA)').click();
  await page.getByTestId('campo-fornitore').locator('input').fill('Neri');
  await page.getByTestId('voce').first().click();
  await page.getByTestId('campo-nome').locator('input').fill('Paolo');
  await page.getByTestId('campo-cognome').locator('input').fill('Neri');
  await page.getByTestId('campo-email').locator('input').fill('p@test.it');
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/gestione\/dipendenti\/9$/);
  // Durante la transizione la pagina di creazione è ancora presente.
  await expect(page.getByTestId('titolo-costi').last()).toContainText('Tariffa oraria concordata');
  expect(persone[1]).toMatchObject({ rapporto: 'Collaboratore', soggettoId: 41, ruolo: 'Operatore' });

  // Le ore le registra Paolo, dal suo accesso.
  chi.collaboratore = true;
  await page.goto('/officina/registra');
  await page.getByTestId('campo-commessa').selectOption({ index: 1 });
  await page.getByTestId('durata-480').click();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  expect(stato.minuti).toBe(480);

  chi.collaboratore = false;
  await page.goto('/gestione/commesse/5');
  await expect(page.getByTestId('riga-manodopera')).toContainText('224,00');
  await page.getByTestId('costo-nuovo').click();
  await page.getByTestId('costo-collaboratore').selectOption({ label: 'Paolo Neri' });
  await expect(page.getByTestId('avviso-a-corpo')).toBeVisible();
  await page.getByTestId('costo-descrizione').fill('Impianto elettrico');
  await page.getByTestId('costo-importo').fill('600');
  await page.getByTestId('costo-salva').click();
  await expect(page.getByTestId('costo')).toContainText('a corpo di Paolo Neri');
  expect(stato.costi[0]).toMatchObject({ collaboratoreId: 9, tipo: 'LavorazioneEsterna', importo: 600 });
  await expect(page.getByTestId('riga-manodopera')).not.toContainText('224,00');
  await expect(page.getByTestId('riga-altro')).toContainText('600,00');
  await expect(page.getByTestId('ore-a-corpo')).toContainText('8 h a corpo');

  await page.getByTestId('menu-collaboratori').click();
  await expect(page.getByTestId('riga-collaboratore')).toContainText('Neri Impianti');
  await expect(page.getByTestId('maturato')).toContainText('600,00');
  await expect(page.getByTestId('differenza')).toContainText('100,00');

  await page.getByTestId('menu-stipendi').click();
  await expect(page.getByLabel('Netto di Verdi Luca')).toBeVisible();
  await expect(page.getByLabel('Netto di Neri Paolo')).toHaveCount(0);
});

test('In Officina il collaboratore registra ore e indisponibilità e non vede importi', async ({ page }) => {
  const stato = await prepara(page, { collaboratore: true }, [LUCA, PAOLO]);
  const chiamate: string[] = [];
  page.on('request', (r) => chiamate.push(new URL(r.url()).pathname));
  const senzaImporti = () => expect(page.locator('ion-app')).not.toContainText(/€|tariffa|compenso/i);

  await page.goto('/');
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  await senzaImporti();

  await page.goto('/officina/registra');
  await page.getByTestId('campo-commessa').selectOption({ index: 1 });
  await page.getByTestId('durata-120').click();
  await senzaImporti();
  await page.getByTestId('salva').click();
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  expect(stato.minuti).toBe(120);

  await page.goto('/officina/storico');
  await expect(page.getByTestId('titolo-assenze')).toHaveText('Indisponibilità');
  await expect(page.getByTestId('assenza-tipo')).toHaveCount(0);
  await page.getByTestId('assenza-dal').fill('2027-03-12');
  await page.getByTestId('assenza-salva').click();
  await expect(page.getByTestId('assenza')).toContainText('Indisponibile');
  expect(stato.assenze[0]).toMatchObject({ tipo: 'Altro', dal: '2027-03-12' });
  await senzaImporti();

  // Le pagine degli importi non si aprono e l'app non le chiede.
  await page.goto('/gestione/collaboratori');
  await expect(page).toHaveURL(/\/officina\/oggi$/);
  expect(chiamate.filter((p) => /\/(admin|gestione)\//.test(p) && p.includes('/api/'))).toEqual([]);
});
