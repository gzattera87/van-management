import { expect, test, type Page, type Route } from '@playwright/test';

test.use({ actionTimeout: 5000 });

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const oggi = iso(new Date());

const cataloghi = { attivita: [{ id: 2, nome: 'Potatura siepi' }], attrezzature: [], mezzi: [], passoMinuti: 15, colleghi: [] };
const indirizzo = { clienteNome: 'Giulia Verdi', indirizzo: 'Via Roma 12, 20900 Monza (MB)', indirizzoEtichetta: 'Villa' };
const clienti = [{
  id: 12, nome: 'Giulia Verdi', indirizzi: [{
    id: 41, etichetta: 'Villa', indirizzoCompleto: indirizzo.indirizzo, latitudine: null, longitudine: null, noteAccesso: null,
    predefinito: true,
  }],
}];
const persone = [
  { id: 10, nome: 'Luca', cognome: 'Bianchi', email: 'luca@test.it', ruolo: 'Operatore', registraOre: true, attivo: true, collegato: true },
];

interface Voce { id: number; descrizione: string; stimaMinuti: number; tipoAttivitaId: number; clienteId: number; chiuso: boolean; riaperta: boolean }
interface Lavoro {
  data: string; oraInizio: string | null; clienteId: number; indirizzoClienteId: number; dipendentiIds: number[];
  attivita: { tipoAttivitaId: number; minuti: number | null; descrizione: string | null }[]; note: string | null;
  lavoroDaFareId: number | null;
}
/** Il "server" condiviso da amministratore e Luca: lista lavori, lavoro collegato, ore registrate e modalità di chiusura. */
interface Archivio { modalita: 'Totale' | 'Parziale'; voci: Voce[]; lavoro: Lavoro | null; registrati: number }

/** Stato e avanzamento di una voce, con le regole del backend (design D2). */
function dto(v: Voce, a: Archivio) {
  const pianificati = a.lavoro?.lavoroDaFareId === v.id && !a.registrati
    ? a.lavoro.attivita.reduce((s, x) => s + (x.minuti ?? 0), 0) * a.lavoro.dipendentiIds.length : 0;
  const registrati = a.lavoro?.lavoroDaFareId === v.id ? a.registrati : 0;
  const utili = Math.min(registrati, v.stimaMinuti);
  const residui = Math.max(0, v.stimaMinuti - pianificati - utili);
  const daOre = !v.riaperta && (a.modalita === 'Totale' ? registrati > 0 : registrati >= v.stimaMinuti);
  const stato = v.chiuso || daOre ? 'Chiuso'
    : a.modalita === 'Parziale' && registrati > 0 ? 'Parziale'
      : residui === 0 ? 'Pianificato' : pianificati || registrati ? 'InParte' : 'DaPianificare';
  return {
    id: v.id, descrizione: v.descrizione, stimaMinuti: v.stimaMinuti, tipoAttivitaId: v.tipoAttivitaId, clienteId: v.clienteId,
    ...indirizzo, tipoAttivitaNome: 'Potatura siepi', indirizzoClienteId: 41, dipendentePreferitoId: null, dipendentePreferitoNome: null,
    nonPrimaDel: null, entroIl: null, note: null, stato, minutiPianificati: pianificati, minutiResidui: residui,
    minutiOltre: Math.max(0, pianificati + registrati - v.stimaMinuti), stima: false, scaduta: false, minutiRegistrati: registrati,
    chiusuraAutomatica: !v.chiuso && daOre, riaperta: v.riaperta,
  };
}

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
    const url = new URL(req.url());
    const percorso = url.pathname.replace('/api/v1/aziende/1/', '');
    const metodo = req.method();
    const l = archivio.lavoro;
    const stato = archivio.registrati ? 'Svolto' : 'DaFare';

    if (percorso === 'cataloghi') return r.fulfill({ json: cataloghi });
    if (percorso === 'clienti') return r.fulfill({ json: clienti });
    if (percorso === 'admin/dipendenti') return r.fulfill({ json: persone });
    if (/^periodi\/\d+\/\d+$/.test(percorso)) return r.fulfill({ json: { anno: 2026, mese: 12, stato: 'Aperto', modificabile: true } });
    if (percorso === 'proposte' || percorso === 'assenze') return r.fulfill({ json: [] });
    if (percorso === 'interventi/suggerimenti') {
      return r.fulfill({ json: { indirizziRecenti: [], attivitaFrequenti: [], attrezzatureFrequenti: [], ultimoMezzoId: null } });
    }
    if (percorso === 'interventi/ultima-visita') return r.fulfill({ status: 204 });

    if (percorso === 'admin/impostazioni') {
      if (metodo === 'PUT') archivio.modalita = (req.postDataJSON() as { modalitaChiusuraLavori: 'Totale' | 'Parziale' }).modalitaChiusuraLavori;
      return r.fulfill({
        json: {
          ragioneSociale: 'Verde srl', partitaIva: null, costoKmPredefinito: 0.4, aliquotaIva: 22, arrotondamentoMinuti: 15,
          contaAndataRitorno: true, oreGiornata: 8, modalitaChiusuraLavori: archivio.modalita,
        },
      });
    }
    if (percorso === 'admin/impostazioni/sede') {
      return r.fulfill({ json: { via: null, cap: null, comune: null, provincia: null, latitudine: null, longitudine: null, daRicalcolare: 0 } });
    }

    if (percorso === 'admin/lista-lavori') {
      if (metodo === 'POST') {
        const nuova = { ...(req.postDataJSON() as Omit<Voce, 'id' | 'chiuso' | 'riaperta'>), id: archivio.voci.length + 1, chiuso: false, riaperta: false };
        archivio.voci.push(nuova);
        return r.fulfill({ status: 201, json: dto(nuova, archivio) });
      }
      const filtro = url.searchParams.get('stato');
      const tutte = archivio.voci.map((v) => dto(v, archivio));
      return r.fulfill({
        json: tutte.filter((v) => filtro === 'tutte' || (filtro === 'chiuse') === (v.stato === 'Chiuso')
          && (filtro !== 'parziali' || v.stato === 'Parziale')),
      });
    }
    const azione = /^admin\/lista-lavori\/(\d+)\/(chiudi|riapri)$/.exec(percorso);
    if (azione && metodo === 'POST') {
      const v = archivio.voci.find((x) => x.id === Number(azione[1]))!;
      if (azione[2] === 'chiudi') { v.chiuso = true; v.riaperta = false; } else v.chiuso = false;
      return r.fulfill({ json: dto(v, archivio) });
    }

    if (percorso === 'admin/lavori-pianificati/occupazione') {
      const giorni = [];
      for (let d = new Date(`${url.searchParams.get('dal')}T12:00:00`); iso(d) <= url.searchParams.get('al')!; d.setDate(d.getDate() + 1)) {
        giorni.push({ data: iso(d), minutiPianificati: 0, minutiCapienza: 480, stima: false, dipendenti: [] });
      }
      return r.fulfill({ json: { giorni } });
    }
    if (percorso === 'admin/lavori-pianificati') {
      if (metodo === 'POST') {
        archivio.lavoro = req.postDataJSON() as Lavoro;
        return r.fulfill({ status: 201, json: {} });
      }
      return r.fulfill({
        json: l ? [{
          ...indirizzo, id: 7, data: l.data, oraInizio: l.oraInizio, clienteId: l.clienteId, indirizzoClienteId: l.indirizzoClienteId,
          note: l.note, stato: 'Pianificato', minutiPrevisti: null, attivita: l.attivita.map((a) => ({ ...a, nome: 'Potatura siepi' })),
          dipendenti: [{ dipendenteId: 10, nome: 'Luca', cognome: 'Bianchi', stato, assente: false, interventoId: archivio.registrati ? 100 : null }],
        }] : [],
      });
    }
    if (percorso === 'agenda') {
      return r.fulfill({
        json: l ? [{
          ...indirizzo, lavoroId: 7, data: l.data, oraInizio: l.oraInizio, clienteId: l.clienteId, indirizzoClienteId: l.indirizzoClienteId,
          indirizzoCompleto: indirizzo.indirizzo, attivita: l.attivita.map((a) => ({ ...a, nome: 'Potatura siepi' })), note: l.note,
          colleghi: [], stato, interventoId: archivio.registrati ? 100 : null,
        }] : [],
      });
    }
    if (percorso === 'interventi' && metodo === 'GET') return r.fulfill({ json: [] });
    if (percorso === 'interventi' && metodo === 'POST') {
      const corpo = req.postDataJSON() as Record<string, unknown>;
      if (corpo['lavoroPianificatoId'] === 7) archivio.registrati = 60;
      return r.fulfill({
        status: 201, json: {
          ...corpo, ...indirizzo, id: 100, mezzoNome: null, minutiTotali: 60, avvisi: [], colleghiIds: [],
          attivita: [{ tipoAttivitaId: 2, nome: 'Potatura siepi', minuti: 60, descrizione: null }], attrezzature: [],
        },
      });
    }
    return r.fulfill({ status: 404, json: {} });
  });
}

async function creaVoce(page: Page, descrizione: string, ore: number) {
  await page.getByTestId('nuovo-lavoro').click();
  await page.getByTestId('voce-descrizione').locator('input').fill(descrizione);
  await page.getByTestId('voce-attivita').click();
  await page.locator('ion-action-sheet button', { hasText: 'Potatura siepi' }).click();
  await page.getByTestId('voce-opzione-cliente').click();
  await page.getByTestId('voce-ore').locator('input').fill(String(ore));
  await page.getByTestId('salva-voce').click();
  await expect(page.getByTestId('salva-voce')).toHaveCount(0);
}

async function filtraStato(page: Page, etichetta: string) {
  await page.getByTestId('lista-filtro-stato').click();
  await page.locator('ion-action-sheet button', { hasText: etichetta }).click();
}

test('le ore registrate chiudono la voce; in modalità Parziale resta Parziale finché non si chiude a mano', async ({ browser }) => {
  const archivio: Archivio = { modalita: 'Totale', voci: [], lavoro: null, registrati: 0 };

  const ufficio = await (await browser.newContext()).newPage();
  await sessione(ufficio, archivio, 1, 'Amministratore');
  await ufficio.goto('/pianificazione');
  await ufficio.getByTestId('vista-lista').click();
  await creaVoce(ufficio, 'Rifacimento prato', 4);
  await expect(ufficio.getByTestId('voce-stato')).toHaveText('Da pianificare');

  // Un lavoro collegato alla voce, per Luca, di 1 h.
  await ufficio.getByTestId('vista-settimana').click();
  await ufficio.getByTestId('nuovo-lavoro').click();
  await ufficio.getByTestId('lavoro-opzione-cliente').click();
  await ufficio.getByTestId('lavoro-voce').click();
  await ufficio.locator('ion-action-sheet button', { hasText: 'Rifacimento prato' }).click();
  await ufficio.getByTestId('assegna-10').click();
  await ufficio.getByTestId('lavoro-durata-60').click();
  await ufficio.getByTestId('salva-lavoro').click();
  await expect(ufficio.getByTestId('salva-lavoro')).toHaveCount(0);
  expect(archivio.lavoro).toMatchObject({ lavoroDaFareId: 1, dipendentiIds: [10] });

  // Luca registra 1 h dal lavoro: in modalità Totale la voce è chiusa dalle ore registrate.
  const luca = await (await browser.newContext()).newPage();
  await sessione(luca, archivio, 10, 'Operatore');
  await luca.goto('/oggi');
  await luca.getByTestId('registra-lavoro').click();
  await expect(luca.getByTestId('durata')).toHaveText('1 h');
  await luca.getByTestId('salva').click();
  await expect(luca.getByTestId('lavoro-svolto')).toBeVisible();

  await ufficio.getByTestId('vista-lista').click();
  await ufficio.reload();
  await ufficio.getByTestId('vista-lista').click();
  await filtraStato(ufficio, 'Chiuse');
  const voce = ufficio.getByTestId('voce-lista').filter({ hasText: 'Rifacimento prato' });
  await expect(voce.getByTestId('voce-stato')).toHaveText('Chiusa · ore registrate');
  await expect(voce.getByTestId('occupazione')).toContainText('1 + 0/4 h');

  // L'amministratore passa a Parziale: la voce ha 1 h su 4, resta Parziale con 3 h da pianificare.
  await ufficio.goto('/impostazioni');
  await ufficio.getByTestId('modalita-parziale').click();
  await ufficio.getByTestId('salva').click();
  await expect.poll(() => archivio.modalita).toBe('Parziale');
  await ufficio.goto('/pianificazione');
  await ufficio.getByTestId('vista-lista').click();
  const parziale = ufficio.getByTestId('voce-lista').filter({ hasText: 'Rifacimento prato' });
  await expect(parziale.getByTestId('voce-stato')).toHaveText('Parziale');
  await expect(parziale.getByTestId('voce-residuo')).toContainText('3 h da pianificare');

  // La chiude a mano: esce dalle aperte e compare tra le chiuse.
  await parziale.click();
  await ufficio.getByTestId('chiudi-voce').click();
  await expect(ufficio.getByTestId('chiudi-voce')).toHaveCount(0);
  await expect(ufficio.getByTestId('voce-lista')).toHaveCount(0);
  await filtraStato(ufficio, 'Chiuse');
  await expect(ufficio.getByTestId('voce-lista').filter({ hasText: 'Rifacimento prato' }).getByTestId('voce-stato')).toHaveText('Chiuso');
});
