import { expect, test, type Page } from '@playwright/test';

test.use({ actionTimeout: 5000, viewport: { width: 1280, height: 800 } });

interface Riga {
  tipo: string;
  id: number | null;
  articoloId: number | null;
  descrizione: string | null;
  quantita: number | null;
  prezzoUnitario: number | null;
}
interface Corpo {
  soggettoId: number;
  oggetto: string;
  rapido: boolean;
  xmin?: number;
  sezioni: { id: number | null; righe: Riga[] }[];
}

const articolo = { id: 5, codice: 'POMPA', descrizione: 'Pompa acqua', prezzoListino: 80 };
const lavorazione = { id: 2, nome: 'Meccanica', tariffaOraria: 45 };
const aliquote = [{ id: 1, codice: '22', percentuale: 22, predefinita: true, attivo: true }];

/** Backend simulato: tiene l'ultima bozza salvata e calcola i totali come farebbe il server. */
async function simula(page: Page, salvataggi: Corpo[], conflitto = false, stato = 'Bozza') {
  const invii: object[] = [];
  let corpo: Corpo | null = null;
  let xmin = 1;
  const scheda = () => {
    const sezioni = (corpo?.sezioni ?? []).map((s, i) => ({
      id: 100 + i,
      titolo: null,
      facoltativa: false,
      selezionata: false,
      importo: 0,
      righe: s.righe.map((r, j) => {
        const prezzo = r.prezzoUnitario ?? 0;
        const quantita = r.quantita ?? 1;
        return {
          ...r,
          id: r.id ?? 1000 + j,
          codice: r.articoloId ? articolo.codice : null,
          descrizione: r.descrizione ?? '',
          unitaMisura: 'pz',
          quantita,
          prezzoUnitario: prezzo,
          costoUnitario: 0,
          scontoPercento: 0,
          aliquotaIvaId: 1,
          percentualeIva: 22,
          importo: quantita * prezzo,
        };
      }),
    }));
    const imponibile = sezioni.flatMap((s) => s.righe).reduce((t, r) => t + r.importo, 0);
    return {
      id: 9,
      anno: 2027,
      numero: 12,
      revisione: 0,
      stato,
      scaduto: false,
      rapido: true,
      soggettoId: 1,
      soggetto: 'Riva Marco',
      soggettoEmail: null,
      veicoloId: null,
      veicolo: null,
      oggetto: corpo?.oggetto ?? '',
      data: '2027-03-01',
      validoFino: '2027-03-31',
      scontoPercento: 0,
      condizioniPagamento: null,
      note: null,
      noteInterne: null,
      imponibile,
      iva: imponibile * 0.22,
      totale: imponibile * 1.22,
      costoTotale: 0,
      margine: imponibile,
      costoParziale: false,
      riepilogo: [],
      inviatoIl: null,
      decisoIl: null,
      motivoRifiuto: null,
      xmin,
      sezioni,
      revisioni: [{ id: 9, revisione: 0, stato }],
      invii,
    };
  };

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
  await page.route('**/api/v1/aziende/1/**', (r) => {
    const req = r.request();
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/gestione/', '');
    const pagina = (elementi: unknown[]) => r.fulfill({ json: { elementi, totale: elementi.length } });
    if (percorso === 'soggetti') {
      return pagina(url.searchParams.get('ruolo') === 'cliente' ? [{ id: 1, nomeCompleto: 'Riva Marco' }] : []);
    }
    // Scegliendo il cliente si legge la sua scheda, per proporne il listino. Un 404 farebbe tornare alla pagina iniziale.
    if (percorso === 'soggetti/1') return r.fulfill({ json: { id: 1, listinoId: null } });
    // In ritardo apposta: Invio sull'oggetto deve valere anche se i veicoli non sono ancora arrivati.
    if (percorso === 'soggetti/1/veicoli') return void setTimeout(() => void r.fulfill({ json: [] }), 1500);
    if (percorso === 'tipi-lavorazione') return pagina([lavorazione]);
    if (percorso === 'aliquote-iva') return pagina(aliquote);
    if (percorso === 'articoli/cerca') {
      return r.fulfill({ json: url.searchParams.get('q')?.toLowerCase().startsWith('pom') ? [articolo] : [] });
    }
    if (percorso === 'preventivi/riga') {
      const manodopera = url.searchParams.has('tipoLavorazioneId');
      return r.fulfill({
        json: {
          tipo: manodopera ? 'Manodopera' : 'Articolo',
          articoloId: manodopera ? null : articolo.id,
          tipoLavorazioneId: manodopera ? lavorazione.id : null,
          distintaBaseId: null,
          codice: manodopera ? null : articolo.codice,
          descrizione: manodopera ? lavorazione.nome : articolo.descrizione,
          unitaMisura: manodopera ? 'h' : 'pz',
          prezzoUnitario: manodopera ? lavorazione.tariffaOraria : articolo.prezzoListino,
          costoUnitario: 30,
          aliquotaIvaId: 1,
          percentualeIva: 22,
          naturaIva: null,
        },
      });
    }
    if (percorso === 'preventivi' && req.method() === 'POST') {
      corpo = req.postDataJSON() as Corpo;
      return r.fulfill({ status: 201, json: scheda() });
    }
    if (percorso === 'preventivi/9' && req.method() === 'PUT') {
      const inviato = req.postDataJSON() as Corpo;
      salvataggi.push(inviato);
      if (conflitto) {
        return r.fulfill({ status: 409, json: { title: 'Il preventivo è cambiato nel frattempo: ricaricalo' } });
      }
      corpo = inviato;
      xmin++;
      return r.fulfill({ json: scheda() });
    }
    if (percorso === 'preventivi/9/email' && req.method() === 'GET') {
      return r.fulfill({
        json: {
          destinatario: 'cliente@test.it',
          oggetto: 'Preventivo 12/2027 – Pompa',
          testo: 'Buongiorno',
          allegato: 'Preventivo 12-2027.pdf',
          postaConfigurata: true,
        },
      });
    }
    if (percorso === 'preventivi/9/email') {
      const email = req.postDataJSON() as { destinatario: string; oggetto: string };
      const invio = { id: 1, inviatoIl: '2027-03-02T09:00:00Z', ...email, inviatoDa: 'Anna Ufficio' };
      invii.unshift(invio);
      return r.fulfill({ json: invio });
    }
    if (percorso === 'preventivi/9') return r.fulfill({ json: scheda() });
    if (percorso === 'preventivi/9/peso') {
      return r.fulfill({ json: { pesoKg: 0, portataResiduaKg: null, senzaPeso: [], datiMancanti: ['veicolo'] } });
    }
    return r.fulfill({ status: 404 });
  });
  await page.route(/\/gestione\/(condizioni|modalita)-pagamento(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
  await page.route(/\/gestione\/listini(\?|$)/, (r) => r.fulfill({ json: { elementi: [], totale: 0 } }));
}

test('Un preventivo rapido si scrive con la sola tastiera', async ({ page }) => {
  const salvataggi: Corpo[] = [];
  await simula(page, salvataggi);
  const scrivi = (testo: string) => page.keyboard.type(testo);
  const premi = (tasto: string) => page.keyboard.press(tasto);
  const voce = (testo: string) => expect(page.getByTestId('voce').filter({ hasText: testo })).toBeVisible();

  await page.goto('/gestione/preventivi/nuovo?rapido=1');
  // Cliente (il cursore è già lì), Invio; oggetto, Invio crea.
  await expect(page.getByTestId('campo-cliente').locator('input')).toBeFocused();
  await scrivi('Riva');
  await voce('Riva Marco');
  await premi('Enter');
  await expect(page.getByTestId('campo-oggetto')).toBeFocused();
  await scrivi('Sostituzione pompa acqua');
  await premi('Enter');

  // L'editor si apre sulla riga nuova: articolo, quantità, prezzo, sconto, riga successiva.
  const nuova = page.getByTestId('nuova-riga').locator('input');
  await expect(nuova).toBeFocused();
  await scrivi('pom');
  await voce('POMPA');
  await premi('Enter');
  await expect(page.getByLabel('Quantità')).toBeFocused();
  await scrivi('2');
  await premi('Enter');
  await expect(page.getByLabel('Prezzo unitario')).toBeFocused();
  await premi('Enter');
  await expect(page.getByLabel('Sconto percentuale')).toBeFocused();
  await premi('Enter');
  await expect(nuova).toBeFocused();

  await scrivi('mecc');
  await voce('Meccanica');
  await premi('Enter');
  await expect(page.getByLabel('Quantità').nth(1)).toBeFocused();
  await premi('Enter');
  await premi('Enter');
  await premi('Enter');
  await expect(nuova).toBeFocused();

  // Alt+freccia sposta la riga in cui si è.
  await premi('Shift+Tab');
  await page.getByLabel('Quantità').nth(1).focus();
  await premi('Alt+ArrowUp');
  await expect(page.getByLabel('Descrizione').first()).toHaveValue('Meccanica');

  await expect(page.getByTestId('salvataggio')).toHaveAttribute('data-stato', 'salvato', { timeout: 10_000 });
  await expect(page.getByTestId('totale')).toContainText('250,10');
  const ultimo = salvataggi.at(-1)!;
  expect(ultimo).toMatchObject({ soggettoId: 1, oggetto: 'Sostituzione pompa acqua', rapido: true });
  expect(ultimo.sezioni[0].righe).toMatchObject([
    { tipo: 'Manodopera', quantita: 1, prezzoUnitario: 45 },
    { tipo: 'Articolo', articoloId: 5, quantita: 2, prezzoUnitario: 80 },
  ]);
  expect(ultimo).not.toHaveProperty('totale');
});

test('Se un’altra persona ha salvato nel frattempo, l’editor propone di ricaricare', async ({ page }) => {
  const salvataggi: Corpo[] = [];
  await simula(page, salvataggi, true);

  await page.goto('/gestione/preventivi/9');
  await page.getByTestId('oggetto').fill('Modificato');

  await expect(page.getByTestId('salvataggio')).toHaveAttribute('data-stato', 'conflitto', { timeout: 10_000 });
  await page.getByTestId('ricarica').click();
  await expect(page.getByTestId('salvataggio')).toHaveAttribute('data-stato', 'salvato');
  expect(salvataggi).toHaveLength(1);
});

test('Un preventivo inviato si spedisce per email e l’invio compare nello storico', async ({ page }) => {
  await simula(page, [], false, 'Inviato');

  await page.goto('/gestione/preventivi/9');
  await page.getByTestId('email').click();
  await expect(page.getByTestId('email-a')).toHaveValue('cliente@test.it');
  await expect(page.getByTestId('email-allegato')).toContainText('Preventivo 12-2027.pdf');
  // Nulla parte senza "Invia".
  await expect(page.getByTestId('invio')).toHaveCount(0);

  await page.getByTestId('email-oggetto').fill('Il suo preventivo');
  await page.getByTestId('email-invia').click();

  await expect(page.getByTestId('finestra-email')).toBeHidden();
  await expect(page.getByTestId('invio')).toContainText('cliente@test.it · Il suo preventivo · Anna Ufficio');
});

test('Su una bozza non c’è “Scrivi email”', async ({ page }) => {
  await simula(page, []);

  await page.goto('/gestione/preventivi/9');

  await expect(page.getByTestId('invia')).toBeVisible();
  await expect(page.getByTestId('email')).toHaveCount(0);
});
