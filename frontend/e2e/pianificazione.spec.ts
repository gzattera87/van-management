import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const oggi = iso(new Date());

const cataloghi = {
  attivita: [{ id: 2, nome: 'Potatura siepi' }], attrezzature: [], mezzi: [{ id: 2, nome: 'Furgone Ducato', targa: 'AB123CD' }],
  passoMinuti: 15, colleghi: [],
};
const clienti = [{
  id: 12, nome: 'Giulia Verdi', indirizzi: [{
    id: 41, etichetta: 'Villa', indirizzoCompleto: 'Via Roma 12, 20900 Monza (MB)', latitudine: null, longitudine: null,
    noteAccesso: null, predefinito: true,
  }],
}];
const persone = [
  { id: 10, nome: 'Luca', cognome: 'Bianchi', email: 'luca@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true },
  { id: 11, nome: 'Marco', cognome: 'Rossi', email: 'marco@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true },
];

interface Lavoro {
  data: string; oraInizio: string | null; clienteId: number; indirizzoClienteId: number; dipendentiIds: number[];
  attivita: { tipoAttivitaId: number; minuti: number | null; descrizione: string | null }[]; note: string | null;
}
/** Il "server": un lavoro pianificato e chi l'ha già registrato, condivisi tra le sessioni. */
interface Archivio { lavoro: Lavoro | null; svolti: Map<number, number>; interventi: Record<string, unknown>[] }

const attivitaPreviste = (l: Lavoro) => l.attivita.map((a) => ({ ...a, nome: 'Potatura siepi' }));
const indirizzo = { clienteNome: 'Giulia Verdi', indirizzo: 'Via Roma 12, 20900 Monza (MB)', indirizzoEtichetta: 'Villa' };

async function sessione(page: Page, archivio: Archivio, dipendenteId: number, ruolo: 'Amministratore' | 'Operatore') {
  await page.addInitScript(() => localStorage.setItem('e2e-utente', '1'));
  await page.route('**/api/v1/me', (r) => r.fulfill({
    json: {
      id: dipendenteId, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId, ruolo, registraOre: ruolo === 'Operatore' }],
    },
  }));
  await page.route('**/api/v1/aziende/1/**', async (r: Route) => {
    const req = r.request();
    const percorso = new URL(req.url()).pathname.replace('/api/v1/aziende/1/', '');
    const stato = (id: number) => (archivio.svolti.has(id) ? 'Svolto' : 'DaFare');
    const l = archivio.lavoro;

    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    if (percorso === 'admin/dipendenti') return r.fulfill({ json: persone });
    if (percorso === 'admin/lista-lavori') return r.fulfill({ json: [] });
    if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 12, stato: 'Aperto', modificabile: true } });
    if (percorso === 'proposte' || percorso === 'assenze') return r.fulfill({ json: [] });
    if (percorso === 'interventi/suggerimenti') {
      return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    }
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });

    if (percorso === 'admin/lavori-pianificati/occupazione') {
      // Due dipendenti da 8 h; il lavoro (se c'è) occupa le sue durate per ogni assegnato.
      const url = new URL(req.url());
      const giorni = [];
      for (let d = new Date(`${url.searchParams.get('dal')}T12:00:00`); iso(d) <= url.searchParams.get('al')!; d.setDate(d.getDate() + 1)) {
        const data = iso(d);
        const minuti = l && l.data === data ? l.attivita.reduce((s, a) => s + (a.minuti ?? 0), 0) : 0;
        const dipendenti = persone.map((p) => ({
          dipendenteId: p.id, minutiPianificati: l?.dipendentiIds.includes(p.id) ? minuti : 0, minutiCapienza: 480, stima: false,
          assenteGiornata: false, minutiAssenza: 0, oreGiornata: 8,
        }));
        giorni.push({
          data, minutiPianificati: dipendenti.reduce((s, x) => s + x.minutiPianificati, 0), minutiCapienza: 960, stima: false, dipendenti,
        });
      }
      return r.fulfill({ json: { giorni } });
    }
    if (percorso === 'admin/lavori-pianificati') {
      if (req.method() === 'POST') {
        archivio.lavoro = req.postDataJSON() as Lavoro;
        return r.fulfill({ status: 201, json: {} });
      }
      return r.fulfill({
        json: l ? [{
          ...indirizzo, id: 7, data: l.data, oraInizio: l.oraInizio, clienteId: l.clienteId, indirizzoClienteId: l.indirizzoClienteId,
          note: l.note, stato: 'Pianificato', minutiPrevisti: null, attivita: attivitaPreviste(l),
          dipendenti: l.dipendentiIds.map((id) => {
            const p = persone.find((x) => x.id === id)!;
            return { dipendenteId: id, nome: p.nome, cognome: p.cognome, stato: stato(id), assente: false, interventoId: archivio.svolti.get(id) ?? null };
          }),
        }] : [],
      });
    }
    if (percorso === 'agenda') {
      return r.fulfill({
        json: l?.dipendentiIds.includes(dipendenteId) ? [{
          ...indirizzo, lavoroId: 7, data: l.data, oraInizio: l.oraInizio, clienteId: l.clienteId, indirizzoClienteId: l.indirizzoClienteId,
          indirizzoCompleto: indirizzo.indirizzo, attivita: attivitaPreviste(l), note: l.note, colleghi: ['Marco'],
          stato: stato(dipendenteId), interventoId: archivio.svolti.get(dipendenteId) ?? null,
        }] : [],
      });
    }
    if (percorso === 'interventi' && req.method() === 'GET') return r.fulfill({ json: archivio.interventi });
    if (percorso === 'interventi' && req.method() === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      const nuovo = {
        ...corpo, ...indirizzo, id: 100, mezzoNome: 'Furgone Ducato', minutiTotali: 120, avvisi: [], colleghiIds: [],
        attivita: [{ tipoAttivitaId: 2, nome: 'Potatura siepi', minuti: 120, descrizione: null }], attrezzature: [],
      };
      archivio.interventi.push(nuovo);
      if (corpo['lavoroPianificatoId'] === 7) archivio.svolti.set(dipendenteId, 100);
      return r.fulfill({ status: 201, json: nuovo });
    }
    return r.fulfill({ status: 404, json: {} });
  });
}

test('dal lavoro pianificato all\'intervento registrato', async ({ browser }) => {
  const archivio: Archivio = { lavoro: null, svolti: new Map(), interventi: [] };

  const ufficio = await (await browser.newContext()).newPage();
  await sessione(ufficio, archivio, 1, 'Amministratore');
  await ufficio.goto('/pianificazione');
  await ufficio.getByTestId('nuovo-lavoro').click();
  await ufficio.getByTestId('lavoro-opzione-cliente').click();
  await ufficio.getByTestId('assegna-10').click();
  await ufficio.getByTestId('assegna-11').click();
  await ufficio.getByTestId('lavoro-attivita-2').click();
  await ufficio.getByTestId('lavoro-durata-120').click();
  await ufficio.getByTestId('salva-lavoro').click();
  await expect(ufficio.getByTestId('stato-10')).toContainText('Da fare');
  expect(archivio.lavoro).toMatchObject({ data: oggi, clienteId: 12, indirizzoClienteId: 41, dipendentiIds: [10, 11] });

  const luca = await (await browser.newContext()).newPage();
  await sessione(luca, archivio, 10, 'Operatore');
  await luca.goto('/oggi');
  await expect(luca.getByTestId('card-lavoro')).toContainText('Giulia Verdi · Villa');
  await expect(luca.getByTestId('card-lavoro')).toContainText('Potatura siepi 2 h · con Marco');
  await luca.getByTestId('registra-lavoro').click();
  await expect(luca.getByTestId('cliente-scelto')).toContainText('Giulia Verdi · Villa');
  await expect(luca.getByTestId('durata')).toHaveText('2 h');
  await luca.getByTestId('mezzo-2').click();
  await luca.getByTestId('salva').click();
  await expect(luca.getByTestId('lavoro-svolto')).toBeVisible();
  await expect(luca.getByTestId('registra-lavoro')).toHaveCount(0);

  await ufficio.reload();
  await expect(ufficio.getByTestId('stato-10')).toContainText('Svolto');
  await expect(ufficio.getByTestId('stato-11')).toContainText('Da fare');
});

test('vista mensile: occupazione del giorno e ritorno alla settimana', async ({ page }) => {
  const archivio: Archivio = {
    lavoro: {
      data: oggi, oraInizio: null, clienteId: 12, indirizzoClienteId: 41, dipendentiIds: [10, 11],
      attivita: [{ tipoAttivitaId: 2, minuti: 120, descrizione: null }], note: null,
    },
    svolti: new Map(), interventi: [],
  };
  await sessione(page, archivio, 1, 'Amministratore');
  await page.goto('/pianificazione');
  await expect(page.getByTestId('stato-10')).toContainText('Da fare');

  await page.getByTestId('vista-mese').click();
  await expect(page.getByTestId('griglia-mese')).toBeVisible();
  const giorno = page.getByTestId(`giorno-mese-${oggi}`);
  await expect(giorno.getByTestId('lavori-giorno')).toHaveText('1 lavoro');
  await expect(giorno.getByTestId('occupazione')).toContainText('4/16');

  await giorno.click();
  await expect(page.getByTestId('griglia-mese')).toHaveCount(0);
  await expect(page.getByTestId('stato-10')).toContainText('Da fare');
  await expect(page.locator(`#giorno-${oggi}`).getByTestId('occupazione')).toContainText('4/16 h');

  // La vista scelta resta: tornando su "Mese" e ricaricando la pagina si riapre il mese.
  await page.getByTestId('vista-mese').click();
  await page.reload();
  await expect(page.getByTestId('griglia-mese')).toBeVisible();
});
