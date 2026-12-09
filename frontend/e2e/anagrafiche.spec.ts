import { expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000 });

/** Backend simulato: l'area amministrativa dell'azienda 1 con un elenco di attrezzature in memoria. */
test('Amministratore crea un\'attrezzatura unitaria e la vede nel catalogo', async ({ page }) => {
  const attrezzature: Record<string, unknown>[] = [
    { id: 1, nome: 'Decespugliatore', tipoCosto: 'Orario', costo: 5, unitaMisura: 'h', ordine: 0, attivo: true },
  ];
  const ricevute: Record<string, unknown>[] = [];

  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: 1, email: 'admin@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Amministratore', registraOre: true }],
    },
  }));
  await page.route('**/api/v1/aziende/1/admin/**', async (r) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/admin/', '');
    if (percorso === 'attrezzature' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      ricevute.push(corpo);
      const nuova = { ...corpo, id: 2, ordine: 1, attivo: true };
      attrezzature.push(nuova);
      return r.fulfill({ status: 201, json: nuova });
    }
    if (percorso === 'attrezzature') return r.fulfill({ json: attrezzature });
    return r.fulfill({ json: [] }); // dipendenti, tipi-attivita, mezzi
  });

  await page.goto('/anagrafiche');
  await page.getByTestId('segmento-attrezzature').click();
  await expect(page.getByTestId('riga')).toHaveCount(1);

  await page.getByTestId('nuovo').click();
  await page.getByTestId('campo-nome').locator('input').fill('Conferimento verde');
  await page.getByTestId('tipo-unitario').click();
  await page.getByTestId('campo-unita').locator('input').fill('viaggio');
  await page.getByTestId('campo-costo').locator('input').fill('35');
  await page.getByTestId('salva').click();

  const riga = page.getByTestId('riga').filter({ hasText: 'Conferimento verde' });
  await expect(riga).toBeVisible();
  await expect(riga).toContainText('A unità');
  await expect(riga).toContainText(/35,00\s€\/viaggio/);
  expect(ricevute).toEqual([{ nome: 'Conferimento verde', tipoCosto: 'Unitario', costo: 35, unitaMisura: 'viaggio', attivo: true }]);
});
