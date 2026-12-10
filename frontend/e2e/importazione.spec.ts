import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const xlsx = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';

/**
 * Backend simulato: l'anteprima dipende dal nome del file caricato (con o senza errore), la conferma aggiunge i mezzi
 * all'elenco in memoria.
 */
test('Amministratore importa i mezzi da Excel: errore, correzione e conferma', async ({ page }) => {
  const mezzi: Record<string, unknown>[] = [];
  const confermati: unknown[] = [];
  const furgone = { riga: 2, nome: 'Furgone', targa: 'AB123CD', costoKm: 0.35 };
  const pickup = { riga: 3, nome: 'Pickup', targa: 'XY987ZW', costoKm: null };

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) =>
    r.fulfill({
      json: {
        id: 1,
        email: 'admin@test.it',
        nomeVisualizzato: null,
        gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Amministratore', registraOre: true }],
      },
    }),
  );
  await page.route('**/health', (r) => r.fulfill({ json: { stato: 'ok' } }));
  // Tutte le rotte dell'azienda: una chiamata non simulata fallirebbe per la rete e l'app passerebbe offline.
  await page.route('**/api/v1/aziende/1/**', async (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '').replace(/^admin\//, '');
    if (percorso === 'importazioni/mezzi/modello')
      return r.fulfill({
        body: Buffer.from('PK finto'),
        contentType: xlsx,
        headers: {
          'Content-Disposition': 'attachment; filename=modello-mezzi.xlsx',
          'Access-Control-Expose-Headers': 'Content-Disposition',
        },
      });
    if (percorso === 'importazioni/mezzi/anteprima') {
      const conErrore = (req.postData() ?? '').includes('mezzi-errore.xlsx');
      const secondo = conErrore
        ? {
            righe: [3],
            stato: 'Errore',
            errori: ['Riga 3: Ripetuto alla riga 2'],
            descrizione: 'Pickup · AB123CD',
            dati: null,
          }
        : { righe: [3], stato: 'Valido', errori: [], descrizione: 'Pickup · XY987ZW', dati: pickup };
      return r.fulfill({
        json: {
          elementi: [
            { righe: [2], stato: 'Valido', errori: [], descrizione: 'Furgone · AB123CD', dati: furgone },
            secondo,
          ],
          valide: conErrore ? 1 : 2,
          errori: conErrore ? 1 : 0,
          giaPresenti: 0,
        },
      });
    }
    if (percorso === 'importazioni/mezzi/conferma') {
      const { elementi } = req.postDataJSON() as {
        elementi: { nome: string; targa: string | null; costoKm: number | null }[];
      };
      confermati.push(...elementi);
      elementi.forEach((e, i) =>
        mezzi.push({ id: i + 1, nome: e.nome, targa: e.targa, costoKm: e.costoKm, attivo: true }),
      );
      return r.fulfill({ json: { creati: elementi.length } });
    }
    if (percorso === 'mezzi') return r.fulfill({ json: mezzi });
    return r.fulfill({ json: [] }); // clienti, dipendenti, tipi-attivita, attrezzature
  });

  await page.goto('/anagrafiche');
  await page.getByTestId('segmento-mezzi').click();
  await expect(page.getByTestId('riga')).toHaveCount(0);
  await page.getByTestId('importa-excel').click();
  await expect(page).toHaveURL(/\/anagrafiche\/importa\/mezzi$/);
  await expect(page.getByText('Importa mezzi')).toBeVisible();

  // 1. Modello
  const download = page.waitForEvent('download');
  await page.getByTestId('scarica-modello').click();
  expect((await download).suggestedFilename()).toBe('modello-mezzi.xlsx');

  // 2. File con una riga in errore: Importa disabilitato.
  await page.getByTestId('file').setInputFiles({ name: 'mezzi-errore.xlsx', mimeType: xlsx, buffer: Buffer.from('x') });
  await expect(page.getByText('Riga 3: Ripetuto alla riga 2')).toBeVisible();
  await expect(page.getByTestId('importa')).toHaveAttribute('aria-disabled', 'true');

  // 3. File corretto: conferma.
  await page.getByTestId('file').setInputFiles({ name: 'mezzi.xlsx', mimeType: xlsx, buffer: Buffer.from('x') });
  await expect(page.getByTestId('stato').filter({ hasText: 'Valido' })).toHaveCount(2);
  await expect(page.getByTestId('riepilogo')).toHaveText('2 da importare');
  await page.getByTestId('importa').click();
  await expect(page.getByTestId('esito')).toContainText('2 mezzi importati');
  expect(confermati).toEqual([furgone, pickup]);

  // 4. Di nuovo nell'elenco, ricaricato.
  await page.getByTestId('vai-elenco').click();
  await expect(page.getByTestId('riga')).toHaveCount(2);
  await expect(page.getByTestId('riga').filter({ hasText: 'Pickup' })).toContainText('XY987ZW');
});
