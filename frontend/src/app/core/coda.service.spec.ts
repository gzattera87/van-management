import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastController } from '@ionic/angular';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { ATTESE_MS, CodaService, attesa } from './coda.service';
import { DbLocaleService, ElementoCoda } from './db-locale.service';
import { AziendaMe, InterventoInput } from './modelli';
import { SessioneService } from './sessione.service';

const url = (azienda: number) => `${environment.apiBase}/api/v1/aziende/${azienda}/interventi`;
const azienda = (id: number): AziendaMe => ({ id, ragioneSociale: `Azienda ${id}`, dipendenteId: id * 10, ruolo: 'Operatore', registraOre: true, logoVersione: null });
const input: InterventoInput = {
  data: '2026-12-09', clienteId: 12, indirizzoClienteId: 41, mezzoId: 2, kmManuali: null, note: null,
  attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }], attrezzature: [],
};

describe('CodaService', () => {
  let http: HttpTestingController;
  let coda: CodaService;
  let messaggi: string[];

  beforeEach(async () => {
    localStorage.clear();
    messaggi = [];
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: ToastController, useValue: { create: async (o: { message: string }) => ({ present: async () => messaggi.push(o.message) }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(SessioneService).me.set({ id: 1, email: 'luca@test.it', nomeVisualizzato: null, gestorePiattaforma: false, aziende: [azienda(1), azienda(2)] });
    await TestBed.inject(AziendaCorrenteService).imposta(1);
    coda = TestBed.inject(CodaService);
  });

  afterEach(() => {
    coda.svuota(); // nessun tentativo pianificato deve sopravvivere al test
    http.verify();
  });

  /** Elemento messo in coda in un'azienda (direttamente nel database, senza far partire l'invio). */
  async function inCoda(aziendaId: number, chiave: string, minuto: number): Promise<void> {
    const e: ElementoCoda = {
      chiave, payload: { ...input, chiaveClient: chiave }, stato: 'DaInviare', errore: null, tentativi: 0,
      creatoIl: `2026-12-09T08:${String(minuto).padStart(2, '0')}:00.000Z`,
    };
    await (await TestBed.inject(DbLocaleService).db(aziendaId)).put('coda', e);
  }

  const leggi = async (aziendaId: number) => (await TestBed.inject(DbLocaleService).db(aziendaId)).getAll('coda');
  const prossima = (azienda = 1) => vi.waitFor(() => http.expectOne((r) => r.method === 'POST' && r.url === url(azienda)));

  it('attesa crescente tra i tentativi: 5 s, 30 s, 2 min, poi sempre 10 min', () => {
    expect([1, 2, 3, 4, 5, 20].map(attesa)).toEqual([5_000, 30_000, 120_000, 600_000, 600_000, 600_000]);
    expect(attesa(0)).toBe(ATTESE_MS[0]);
  });

  it('invia in ordine di inserimento; un rifiuto 4xx resta "Da correggere" e non blocca i successivi', async () => {
    // Inseriti in disordine: conta l'ora di creazione.
    await inCoda(1, 'c', 3);
    await inCoda(1, 'a', 1);
    await inCoda(1, 'b', 2);

    const invio = coda.invia();
    const r1 = await prossima();
    expect(r1.request.body.chiaveClient).toBe('a');
    r1.flush({}, { status: 201, statusText: 'Created' });

    const r2 = await prossima();
    expect(r2.request.body.chiaveClient).toBe('b');
    r2.flush({ title: 'Il mese è in verifica: chiedi all\'amministratore' }, { status: 409, statusText: 'Conflict' });

    const r3 = await prossima();
    expect(r3.request.body.chiaveClient).toBe('c');
    r3.flush({}, { status: 201, statusText: 'Created' });

    expect(await invio).toBe(2);
    const resto = await leggi(1);
    expect(resto.map((e) => [e.chiave, e.stato, e.errore])).toEqual([['b', 'DaCorreggere', 'Il mese è in verifica: chiedi all\'amministratore']]);
    expect(coda.elementi().map((e) => e.chiave)).toEqual(['b']);
    expect(coda.totale()).toBe(1);
    expect(coda.inviati()).toBe(2);
    expect(messaggi).toEqual(['2 interventi inviati']);
  });

  it('errore di rete o del server: si ferma, conserva l\'ordine e riprova dopo l\'attesa', async () => {
    await inCoda(1, 'a', 1);
    await inCoda(1, 'b', 2);
    const timeout = vi.spyOn(globalThis, 'setTimeout');

    const primo = coda.invia();
    (await prossima()).error(new ProgressEvent('error'), { status: 0 });
    expect(await primo).toBe(0);
    // Nessun invio di "b" dopo l'errore su "a" (http.verify in afterEach).
    let a = (await leggi(1)).find((e) => e.chiave === 'a')!;
    expect([a.stato, a.tentativi]).toEqual(['DaInviare', 1]);
    expect(timeout).toHaveBeenCalledWith(expect.any(Function), 5_000);

    // "Invia ora" non aspetta: secondo tentativo, risposta 503 → attesa successiva.
    const secondo = coda.inviaOra();
    (await prossima()).flush(null, { status: 503, statusText: 'Service Unavailable' });
    expect(await secondo).toBe(0);
    a = (await leggi(1)).find((e) => e.chiave === 'a')!;
    expect(a.tentativi).toBe(2);
    expect(timeout).toHaveBeenCalledWith(expect.any(Function), 30_000);
    expect(messaggi).toEqual([]);
    timeout.mockRestore();
  });

  it('dopo un cambio di azienda la coda va alla rotta dell\'azienda d\'origine', async () => {
    await inCoda(1, 'di-a', 1);
    await TestBed.inject(AziendaCorrenteService).imposta(2);
    await coda.ricarica();
    // Non compare nella scheda Oggi dell'azienda B, ma conta nel totale del dispositivo.
    expect(coda.elementi()).toEqual([]);
    expect(coda.totale()).toBe(1);

    const invio = coda.invia();
    const r = await prossima(1);
    expect(r.request.body.chiaveClient).toBe('di-a');
    r.flush({}, { status: 201, statusText: 'Created' });
    expect(await invio).toBe(1);
    expect(await leggi(1)).toEqual([]);
  });

  it('conserva il lavoro pianificato nella richiesta inviata più tardi', async () => {
    await coda.accoda({ ...input, lavoroPianificatoId: 7 }, 'dal-lavoro');
    const r = await prossima();
    expect(r.request.body).toMatchObject({ chiaveClient: 'dal-lavoro', lavoroPianificatoId: 7 });
    r.flush({}, { status: 201, statusText: 'Created' });
    await vi.waitFor(() => expect(messaggi).toEqual(['1 intervento inviato']));
  });

  it('modifica e scarto solo sul dispositivo; la modifica rimette "Da inviare"', async () => {
    await inCoda(1, 'a', 1);
    const db = await TestBed.inject(DbLocaleService).db(1);
    await db.put('coda', { ...(await db.get('coda', 'a'))!, stato: 'DaCorreggere', errore: 'Attrezzatura disattivata', tentativi: 3 });

    const modifica = coda.modifica('a', { ...input, note: 'senza tosaerba' });
    // Dopo la modifica parte l'invio, con la stessa chiave.
    const r = await prossima();
    expect(r.request.body).toMatchObject({ chiaveClient: 'a', note: 'senza tosaerba' });
    r.error(new ProgressEvent('error'), { status: 0 });
    await modifica;
    await vi.waitFor(async () => expect((await db.get('coda', 'a'))!.stato).toBe('DaInviare'));
    expect((await db.get('coda', 'a'))!.errore).toBeNull();

    await coda.scarta('a');
    expect(await leggi(1)).toEqual([]);
    expect(coda.totale()).toBe(0);
  });

  it('accoda con la chiave del tentativo online e conta gli interventi di tutte le aziende', async () => {
    await inCoda(2, 'altra', 1);
    const e = await coda.accoda(input, 'chiave-online');
    expect(e.payload.chiaveClient).toBe('chiave-online');
    expect(e.stato).toBe('DaInviare');
    expect(await coda.contaTutti()).toBe(2);

    // L'invio automatico parte subito: prima l'azienda 1, poi la 2.
    (await prossima(1)).flush({}, { status: 201, statusText: 'Created' });
    (await prossima(2)).flush({}, { status: 201, statusText: 'Created' });
    await vi.waitFor(() => expect(messaggi).toEqual(['2 interventi inviati']));
    expect(await coda.contaTutti()).toBe(0);
  });
});
