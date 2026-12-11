import { type Page, expect, test } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const CODICE = 'codice-di-prova-abcdefghijklmnop';

/** Backend simulato e condiviso tra i due utenti: il dipendente creato, il suo invito e l'accettazione. */
function backend() {
  const dipendenti: Record<string, unknown>[] = [];
  let invito: Record<string, unknown> | null = null;
  let usato = false;
  const profilo = (email: string, aziende: object[]) => ({
    id: 1,
    email,
    nomeVisualizzato: null,
    gestorePiattaforma: false,
    aziende,
  });
  const azienda = (ruolo: string) => ({
    id: 1,
    ragioneSociale: 'Verde Brianza',
    dipendenteId: 10,
    ruolo,
    registraOre: true,
  });

  async function amministratore(page: Page, origine: string) {
    await page.route('**/api/v1/me', (r) => r.fulfill({ json: profilo('mario@test.it', [azienda('Amministratore')]) }));
    await page.route('**/api/v1/aziende/1/**', (r) => {
      const req = r.request();
      const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
      if (percorso === 'admin/dipendenti' && req.method() === 'POST') {
        const nuovo = { ...(req.postDataJSON() as Record<string, unknown>), id: 11, attivo: true, collegato: false };
        dipendenti.push(nuovo);
        return r.fulfill({ status: 201, json: nuovo });
      }
      if (percorso === 'admin/dipendenti') return r.fulfill({ json: dipendenti });
      if (percorso === 'admin/dipendenti/11/invito') {
        if (req.method() === 'POST') {
          invito = {
            id: 1,
            link: `${origine}/invito/${CODICE}`,
            creatoDaNome: 'Mario Rossi',
            creatoIl: new Date().toISOString(),
            scadeIl: new Date(Date.now() + 7 * 86_400_000).toISOString(),
          };
          return r.fulfill({ status: 201, json: invito });
        }
        return invito ? r.fulfill({ json: invito }) : r.fulfill({ status: 204 });
      }
      return r.fulfill({ json: [] });
    });
  }

  /** L'invitato accede con un'email diversa da quella scritta nella scheda: non ha aziende finché non accetta. */
  async function invitato(page: Page) {
    await page.route('**/api/v1/me', (r) =>
      r.fulfill({ json: profilo('luca.b.92@test.it', usato ? [azienda('Operatore')] : []) }),
    );
    await page.route('**/api/v1/aziende/1/**', (r) => r.fulfill({ json: [] }));
    await page.route('**/api/v1/inviti/**', (r) => {
      if (usato || !r.request().url().includes(CODICE))
        return r.fulfill({ status: 410, json: { title: 'Invito non più valido' } });
      if (r.request().url().endsWith('/accetta')) {
        usato = true;
        return r.fulfill({ json: { aziendaId: 1 } });
      }
      return r.fulfill({
        json: {
          aziendaId: 1,
          ragioneSociale: 'Verde Brianza',
          nomeDipendente: 'Luca Bianchi',
          invitanteNome: 'Mario Rossi',
          scadeIl: new Date(Date.now() + 86_400_000).toISOString(),
          giaCollegato: false,
        },
      });
    });
  }

  return { amministratore, invitato };
}

test('Il dipendente invitato accede dal link con un\'altra email e arriva su "Oggi"', async ({ browser, baseURL }) => {
  const server = backend();
  const origine = new URL(baseURL!).origin;

  // L'Amministratore crea il dipendente e genera l'invito.
  const admin = await (await browser.newContext()).newPage();
  await admin.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await server.amministratore(admin, origine);
  await admin.goto('/anagrafiche');
  await admin.getByTestId('segmento-dipendenti').click();
  await admin.getByTestId('nuovo').click();
  await admin.getByTestId('campo-nome').locator('input').fill('Luca');
  await admin.getByTestId('campo-cognome').locator('input').fill('Bianchi');
  await admin.getByTestId('campo-email').locator('input').fill('luca.bianchi@test.it');
  await admin.getByTestId('campo-costo-orario').locator('input').fill('32');
  await admin.getByTestId('salva').click();
  await admin.getByTestId('riga').filter({ hasText: 'Bianchi' }).click();
  await admin.getByTestId('genera-invito').click();
  await expect(admin.getByTestId('qr-invito')).toBeVisible();
  const link = (await admin.getByTestId('link-invito').innerText()).trim();
  expect(link).toBe(`${origine}/invito/${CODICE}`);

  // L'invitato apre il link senza sessione, accede e accetta.
  const luca = await (await browser.newContext()).newPage();
  await server.invitato(luca);
  await luca.goto(link);
  await expect(luca).toHaveURL(/\/login$/);
  await luca.locator('input[type="email"]').fill('luca.b.92@test.it');
  await luca.locator('input[type="password"]').fill('segreta1');
  await luca.getByTestId('accedi').click();
  await expect(luca.getByTestId('anteprima')).toContainText('Mario Rossi ti invita in Verde Brianza come Luca Bianchi');
  await luca.getByTestId('accetta').click();
  await expect(luca).toHaveURL(/\/oggi$/);

  // Il link è usato.
  await luca.goto(link);
  await expect(luca.getByTestId('non-valido')).toContainText('Invito non più valido');
});
