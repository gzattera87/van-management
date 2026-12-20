import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';

/**
 * Backend simulato: l'anteprima dipende dal nome del file caricato (con o senza errore), la conferma aggiunge le unità
 * all'elenco in memoria.
 */
test("L'Ufficio importa le unità di misura da Excel: errore, correzione e conferma", async ({ page }) => {
  const unita: Record<string, unknown>[] = [];
  const confermati: unknown[] = [];
  const quintale = { riga: 2, sigla: 'q', descrizione: 'Quintale', decimali: 1 };
  const bancale = { riga: 3, sigla: 'bnc', descrizione: 'Bancale', decimali: 0 };

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'ufficio@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Officina srl', dipendenteId: 10, ruolo: 'Ufficio', registraOre: false }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  await page.route('**/api/v1/aziende/1/**', async (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/gestione/', '');
    if (percorso === 'importazioni/unita-misura/modello')
      return r.fulfill({
        body: Buffer.from('PK finto'),
        contentType: xlsx,
        headers: {
          'Content-Disposition': 'attachment; filename=modello-unita-misura.xlsx',
          'Access-Control-Expose-Headers': 'Content-Disposition',
        },
      });
    if (percorso === 'importazioni/unita-misura/anteprima') {
      const conErrore = (req.postData() ?? '').includes('unita-errore.xlsx');
      const secondo = conErrore
        ? { righe: [3], stato: 'Errore', errori: ['Riga 3: Ripetuto alla riga 2'], descrizione: 'bnc', dati: null }
        : { righe: [3], stato: 'Valido', errori: [], descrizione: 'bnc', dati: bancale };
      return r.fulfill({
        json: {
          elementi: [{ righe: [2], stato: 'Valido', errori: [], descrizione: 'q', dati: quintale }, secondo],
          valide: conErrore ? 1 : 2,
          errori: conErrore ? 1 : 0,
          giaPresenti: 0,
        },
      });
    }
    if (percorso === 'importazioni/unita-misura/conferma') {
      const { elementi } = req.postDataJSON() as { elementi: Record<string, unknown>[] };
      confermati.push(...elementi);
      elementi.forEach((e, i) => unita.push({ ...e, id: i + 1, ordine: i, sistema: false, attivo: true }));
      return r.fulfill({ json: { creati: elementi.length } });
    }
    return r.fulfill({ json: { elementi: unita, totale: unita.length } });
  });

  await page.goto('/gestione/unita-misura');
  await expect(page.getByTestId('nessuno')).toBeVisible();
  await page.getByTestId('importa-excel').click();
  await expect(page).toHaveURL(/\/gestione\/importa\/unita-misura$/);
  await expect(page.getByText('Importa unità di misura')).toBeVisible();

  // 1. Modello
  const download = page.waitForEvent('download');
  await page.getByTestId('scarica-modello').click();
  expect((await download).suggestedFilename()).toBe('modello-unita-misura.xlsx');

  // 2. File con una riga in errore: Importa disabilitato.
  await page.getByTestId('file').setInputFiles({ name: 'unita-errore.xlsx', mimeType: xlsx, buffer: Buffer.from('x') });
  await expect(page.getByText('Riga 3: Ripetuto alla riga 2')).toBeVisible();
  await expect(page.getByTestId('importa')).toHaveAttribute('aria-disabled', 'true');

  // 3. File corretto: conferma.
  await page.getByTestId('file').setInputFiles({ name: 'unita.xlsx', mimeType: xlsx, buffer: Buffer.from('x') });
  await expect(page.getByTestId('stato').filter({ hasText: 'Valido' })).toHaveCount(2);
  await expect(page.getByTestId('riepilogo')).toHaveText('2 da importare');
  await page.getByTestId('importa').click();
  await expect(page.getByTestId('esito')).toContainText('2 unità di misura importate');
  expect(confermati).toEqual([quintale, bancale]);

  // 4. Di nuovo nell'elenco, ricaricato.
  await page.getByTestId('vai-elenco').click();
  await expect(page.getByTestId('riga')).toHaveCount(2);
  await expect(page.getByTestId('riga').filter({ hasText: 'Bancale' })).toContainText('bnc');
});
