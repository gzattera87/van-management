import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const indirizzo = (id: number, extra: Record<string, unknown> = {}) => ({
  id, etichetta: null, via: 'Via Roma 12', cap: '20900', comune: 'Monza', provincia: 'MB',
  indirizzoCompleto: 'Via Roma 12, 20900 Monza (MB)', latitudine: 45.58, longitudine: 9.27,
  distanzaKm: 18.4, statoDistanza: 'Calcolata', distanzaCalcolataIl: '2026-12-01T10:00:00Z',
  noteAccesso: null, predefinito: true, attivo: true, ...extra,
});

const cliente = (id: number, nome: string, extra: Record<string, unknown> = {}) => ({
  id, tipo: 'Privato', nome, partitaIva: null, codiceFiscale: null, codiceSdi: null, pec: null, email: null,
  telefono: null, note: null, addebitaTrasferta: true, daVerificare: false, attivo: true, indirizzi: [indirizzo(id * 10)], ...extra,
});

async function accediComeAdmin(page: Page) {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'admin@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Amministratore', registraOre: true }],
    },
  }));
}

test('Amministratore filtra i clienti da verificare, vede le distanze e conferma il suggerimento', async ({ page }) => {
  const clienti = [
    cliente(1, 'Giulia Verdi', {
      indirizzi: [indirizzo(10), indirizzo(11, {
        etichetta: 'Rustico', via: 'Strada vicinale 4', indirizzoCompleto: 'Strada vicinale 4, 20900 Monza (MB)',
        latitudine: null, longitudine: null, distanzaKm: null, statoDistanza: 'NonTrovato', predefinito: false,
      })],
    }),
    cliente(2, 'Bar Centrale', { daVerificare: true }),
  ];
  const ricerche: string[] = [];

  await accediComeAdmin(page);
  await page.route('**/api/v1/aziende/1/admin/**', async (r) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/admin/', '');
    if (percorso === 'clienti') {
      ricerche.push(url.search);
      const soloDaVerificare = url.searchParams.get('daVerificare') === 'true';
      return r.fulfill({ json: clienti.filter((c) => !soloDaVerificare || c.daVerificare) });
    }
    const m = /^clienti\/(\d+)(\/conferma)?$/.exec(percorso);
    if (m) {
      const c = clienti.find((x) => x.id === Number(m[1]))!;
      if (m[2]) c.daVerificare = false;
      return r.fulfill({ json: c });
    }
    return r.fulfill({ json: [] });
  });

  await page.goto('/anagrafiche');
  await expect(page.getByTestId('riga')).toHaveCount(2);
  await expect(page.getByTestId('riga').filter({ hasText: 'Bar Centrale' }).getByTestId('badge-da-verificare')).toBeVisible();

  await page.getByTestId('solo-da-verificare').click();
  await expect(page.getByTestId('riga')).toHaveCount(1);
  expect(ricerche.at(-1)).toContain('daVerificare=true');
  await page.getByTestId('solo-da-verificare').click();
  await expect(page.getByTestId('riga')).toHaveCount(2);

  // Dettaglio: badge della distanza, messaggio per l'indirizzo non trovato, link a Maps solo se ci sono coordinate.
  await page.getByTestId('riga').filter({ hasText: 'Giulia Verdi' }).click();
  await expect(page.getByTestId('indirizzo')).toHaveCount(2);
  await expect(page.getByTestId('stato-distanza').first()).toHaveText(/18,4\s*km/);
  await expect(page.getByTestId('stato-distanza').nth(1)).toHaveText('non trovato');
  await expect(page.getByText('Distanza non calcolata: correggi l\'indirizzo o inseriscila a mano')).toBeVisible();
  await expect(page.getByTestId('apri-maps')).toHaveCount(1);
  await expect(page.getByTestId('apri-maps').locator('a')).toHaveAttribute('href', 'https://www.google.com/maps/search/?api=1&query=45.58,9.27');
  await page.getByRole('button', { name: 'Chiudi' }).click();

  // Suggerimento: conferma.
  await page.getByTestId('riga').filter({ hasText: 'Bar Centrale' }).click();
  await expect(page.getByTestId('banner-da-verificare')).toBeVisible();
  await page.getByTestId('conferma').click();
  await expect(page.getByTestId('banner-da-verificare')).toHaveCount(0);
  await page.getByRole('button', { name: 'Chiudi' }).click();
  await expect(page.getByTestId('badge-da-verificare')).toHaveCount(0);
});

test('Amministratore salva la sede e segue il ricalcolo guidato a blocchi', async ({ page }) => {
  let sede = { via: null, cap: null, comune: null, provincia: null, latitudine: null, longitudine: null, daRicalcolare: 0 } as Record<string, unknown>;
  let rimanenti = 45;
  const blocchi: string[] = [];

  await accediComeAdmin(page);
  await page.route('**/api/v1/aziende/1/admin/**', async (r) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/admin/', '');
    if (percorso === 'impostazioni') {
      return r.fulfill({ json: { ragioneSociale: 'Verde srl', partitaIva: null, costoKmPredefinito: 0.5, aliquotaIva: 22, arrotondamentoMinuti: 15, contaAndataRitorno: true } });
    }
    if (percorso === 'impostazioni/sede' && req.method() === 'PUT') {
      sede = { ...(req.postDataJSON() as object), latitudine: 45.46, longitudine: 9.19, daRicalcolare: rimanenti };
      return r.fulfill({ json: sede });
    }
    if (percorso === 'impostazioni/sede') return r.fulfill({ json: { ...sede, daRicalcolare: rimanenti } });
    if (percorso === 'distanze/ricalcola') {
      blocchi.push(url.searchParams.get('blocco')!);
      const elaborati = Math.min(20, rimanenti);
      rimanenti -= elaborati;
      return r.fulfill({ json: { elaborati, rimanenti } });
    }
    return r.fulfill({ status: 404 });
  });

  await page.goto('/impostazioni');
  await expect(page.getByTestId('sede-posizione')).toHaveCount(0);
  await page.getByTestId('sede-via').locator('input').fill('Via Sede 1');
  await page.getByTestId('sede-cap').locator('input').fill('20100');
  await page.getByTestId('sede-comune').locator('input').fill('Milano');
  await page.getByTestId('sede-provincia').locator('input').fill('mi');
  await page.getByTestId('salva-sede').click();

  await expect(page.getByTestId('sede-posizione')).toHaveText('Posizione trovata');
  await expect(page.getByTestId('sede-mappa')).toBeVisible();
  await expect(page.getByText('Distanze ricalcolate: 45')).toBeVisible();
  expect(blocchi).toEqual(['20', '20', '20']);
  await expect(page.getByTestId('ricalcola-distanze')).toHaveCount(0);
});
