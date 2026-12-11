import { type Page, expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000 });

/** PNG 1×1 restituito dal backend simulato al posto di quello caricato. */
const PNG_SALVATO = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==',
  'base64',
);

/** Backend simulato e condiviso tra i due utenti: il logo dell'azienda 1. */
function backend() {
  let versione: string | null = null;
  const caricati: Buffer[] = [];

  async function collega(page: Page, ruolo: 'Amministratore' | 'Operatore') {
    await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
    await page.route('**/api/v1/me', (r) => r.fulfill({
      json: {
        id: 1, email: 'utente@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
        aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo, registraOre: true, logoVersione: versione }],
      },
    }));
    await page.route('**/api/v1/aziende/1/**', (r) => {
      const req = r.request();
      const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
      if (percorso === 'logo') return r.fulfill({ body: PNG_SALVATO, contentType: 'image/png' });
      if (percorso === 'admin/impostazioni/logo') {
        if (req.method() === 'DELETE') {
          versione = null;
          return r.fulfill({ status: 204 });
        }
        caricati.push(req.postDataBuffer()!);
        versione = 'v1';
        return r.fulfill({ json: { versione } });
      }
      if (percorso === 'admin/impostazioni')
        return r.fulfill({ json: { ragioneSociale: 'Verde srl', partitaIva: null, costoKmPredefinito: 0.4, aliquotaIva: 22,
          arrotondamentoMinuti: 15, contaAndataRitorno: true, oreGiornata: 8 } });
      if (percorso === 'admin/impostazioni/sede')
        return r.fulfill({ json: { via: null, cap: null, comune: null, provincia: null, latitudine: null, longitudine: null, daRicalcolare: 0 } });
      return r.fulfill({ json: [] });
    });
  }

  return { collega, caricati };
}

const logoIntestazione = (page: Page) => page.locator('ion-header ion-toolbar').getByTestId('logo-azienda');

/** Un PNG 600×300 disegnato dal browser: l'app deve ridimensionarlo prima di inviarlo. */
async function pngGrande(page: Page): Promise<Buffer> {
  const base64 = await page.evaluate(() => {
    const tela = document.createElement('canvas');
    tela.width = 600;
    tela.height = 300;
    const c = tela.getContext('2d')!;
    c.fillStyle = '#2e7d32';
    c.fillRect(0, 0, 600, 300);
    return tela.toDataURL('image/png').split(',')[1];
  });
  return Buffer.from(base64, 'base64');
}

test("L'Amministratore carica e rimuove il logo; un Operatore lo vede nell'intestazione", async ({ browser }) => {
  const server = backend();
  const admin = await (await browser.newContext()).newPage();
  await server.collega(admin, 'Amministratore');
  await admin.goto('/impostazioni');
  await expect(logoIntestazione(admin)).toHaveAttribute('data-logo', 'app');

  await expect(admin.getByTestId('carica-logo')).toBeVisible();
  await admin.getByTestId('file-logo').setInputFiles({ name: 'logo.png', mimeType: 'image/png', buffer: await pngGrande(admin) });

  await expect(logoIntestazione(admin)).toHaveAttribute('data-logo', 'azienda');
  await expect(admin.getByTestId('nome-azienda')).toHaveText('Verde srl');
  await expect(admin.getByTestId('sezione-logo').getByTestId('logo-azienda')).toHaveAttribute('data-logo', 'azienda');
  // Inviato un PNG ridotto a 256×128 (larghezza e altezza stanno nell'intestazione IHDR).
  const corpo = server.caricati[0];
  const inizio = corpo.indexOf(Buffer.from([0x89, 0x50, 0x4e, 0x47]));
  expect([corpo.readUInt32BE(inizio + 16), corpo.readUInt32BE(inizio + 20)]).toEqual([256, 128]);

  const operatore = await (await browser.newContext()).newPage();
  await server.collega(operatore, 'Operatore');
  await operatore.goto('/oggi');
  await expect(logoIntestazione(operatore)).toHaveAttribute('data-logo', 'azienda');
  await expect(operatore.getByTestId('nome-azienda')).toHaveText('Verde srl');

  await admin.getByTestId('rimuovi-logo').click();
  await admin.getByTestId('conferma-rimozione-logo').click();
  await expect(logoIntestazione(admin)).toHaveAttribute('data-logo', 'app');
  await expect(admin.getByTestId('rimuovi-logo')).toHaveCount(0);
});
