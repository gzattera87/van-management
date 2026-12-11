import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ModalController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import {
  AssegnazioneLavoro, Dipendente, GiornoOccupazione, LavoroPianificato, Occupazione, OccupazioneDipendente,
} from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { CHIAVE_VISTA, PianificazionePage } from './pianificazione.page';

const persone = [
  { id: 10, nome: 'Luca', cognome: 'Bianchi', registraOre: true, attivo: true },
  { id: 11, nome: 'Marco', cognome: 'Neri', registraOre: true, attivo: true },
] as Dipendente[];

const assegnato = (dipendenteId: number, nome: string): AssegnazioneLavoro =>
  ({ dipendenteId, nome, cognome: 'X', stato: 'DaFare', assente: false, interventoId: null });
const lavoro = (id: number, data: string, dipendenti: AssegnazioneLavoro[], extra: Partial<LavoroPianificato> = {}): LavoroPianificato => ({
  id, data, oraInizio: null, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 12',
  indirizzoEtichetta: null, note: null, stato: 'Pianificato', minutiPrevisti: 180, attivita: [], dipendenti, ...extra,
});

const dip = (dipendenteId: number, minutiPianificati: number, extra: Partial<OccupazioneDipendente> = {}): OccupazioneDipendente => ({
  dipendenteId, minutiPianificati, minutiCapienza: 480, stima: false, assenteGiornata: false, minutiAssenza: 0, oreGiornata: 8,
  ...extra,
});
const giorno = (data: string, dipendenti: OccupazioneDipendente[]): GiornoOccupazione => ({
  data,
  minutiPianificati: dipendenti.reduce((s, d) => s + d.minutiPianificati, 0),
  minutiCapienza: dipendenti.reduce((s, d) => s + d.minutiCapienza, 0),
  stima: dipendenti.some((d) => d.stima),
  dipendenti,
});
/** Un giorno vuoto per ogni data dell'intervallo, con i giorni indicati sovrascritti. */
function occupazioneDi(dal: string, al: string, giorni: GiornoOccupazione[] = []): Occupazione {
  const out: GiornoOccupazione[] = [];
  for (let d = new Date(`${dal}T12:00:00`); d <= new Date(`${al}T12:00:00`); d.setDate(d.getDate() + 1)) {
    const data = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    out.push(giorni.find((g) => g.data === data) ?? giorno(data, [dip(10, 0), dip(11, 0)]));
  }
  return { giorni: out };
}

/** Settimana del 14-20 dicembre 2026 ("oggi" è giovedì 17). */
const settimana = [
  giorno('2026-12-17', [dip(10, 300), dip(11, 180)]),
  giorno('2026-12-18', [dip(10, 0), dip(11, 0, { minutiAssenza: 120, minutiCapienza: 360 })]),
  giorno('2026-12-19', [dip(10, 0), dip(11, 0)]),
  giorno('2026-12-20', [dip(10, 180), dip(11, 0)]),
];
const lavoriSettimana = [
  lavoro(1, '2026-12-17', [assegnato(10, 'Luca'), assegnato(11, 'Marco')]),
  lavoro(2, '2026-12-17', [assegnato(10, 'Luca')], { minutiPrevisti: 120 }),
  lavoro(3, '2026-12-20', [assegnato(10, 'Luca')]),
];

interface Opzioni {
  largo?: boolean;
  elenco?: (dal: string, al: string) => Promise<LavoroPianificato[]>;
  occupazione?: (dal: string, al: string, dipendenteId?: number | null) => Promise<Occupazione>;
}

describe('PianificazionePage', () => {
  let api: { elenco: ReturnType<typeof vi.fn>; occupazione: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 17, 10));
    localStorage.removeItem(CHIAVE_VISTA);
    Element.prototype.scrollIntoView = vi.fn();
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.removeItem(CHIAVE_VISTA);
  });

  async function monta(o: Opzioni = {}): Promise<ComponentFixture<PianificazionePage>> {
    window.matchMedia = vi.fn(() => ({
      matches: o.largo ?? false, addEventListener: () => undefined, removeEventListener: () => undefined,
    })) as unknown as typeof window.matchMedia;
    api = {
      elenco: vi.fn(o.elenco ?? (async () => lavoriSettimana)),
      occupazione: vi.fn(o.occupazione ?? (async (dal: string, al: string) => occupazioneDi(dal, al, settimana))),
    };
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [PianificazionePage],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: AnagraficheService, useValue: { dipendenti: async () => persone } },
        { provide: ClientiService, useValue: { clienti: signal([]), carica: async () => undefined } },
        { provide: ModalController, useValue: {} },
        { provide: ToastController, useValue: { create: vi.fn(async () => ({ present: async () => undefined })) } },
      ],
    }).compileComponents();
    const f = TestBed.createComponent(PianificazionePage);
    await f.componentInstance.ionViewWillEnter();
    await f.whenStable();
    f.detectChanges();
    return f;
  }

  const trova = (f: ComponentFixture<PianificazionePage>, testid: string) =>
    (f.nativeElement as HTMLElement).querySelector<HTMLElement>(`[data-testid="${testid}"]`);
  const testoOccupazione = (el: HTMLElement | null) =>
    [...(el?.querySelectorAll('app-occupazione .testo') ?? [])].map((x) => x.textContent!.trim());

  it('le risposte e gli errori di un filtro superato si ignorano', async () => {
    const richieste: { risolvi: (l: LavoroPianificato[]) => void; rifiuta: (e: unknown) => void }[] = [];
    const f = await monta({ elenco: async () => [] });
    api.elenco.mockImplementation(() => new Promise<LavoroPianificato[]>((risolvi, rifiuta) => richieste.push({ risolvi, rifiuta })));
    const pagina = f.componentInstance;
    const toast = TestBed.inject(ToastController).create as ReturnType<typeof vi.fn>;

    const diA = pagina.filtraDipendente(10);
    const diTutti = pagina.filtraDipendente(null);
    richieste[1].risolvi([{ id: 2 } as LavoroPianificato]);
    richieste[0].risolvi([{ id: 1 } as LavoroPianificato]);
    await Promise.all([diA, diTutti]);
    expect(pagina.lavori().map((l) => l.id)).toEqual([2]);

    const lenta = pagina.filtraCliente(1);
    const ultima = pagina.filtraCliente(2);
    richieste[3].risolvi([{ id: 3 } as LavoroPianificato]);
    richieste[2].rifiuta(new Error('rete'));
    await Promise.all([lenta, ultima]);
    expect(pagina.lavori().map((l) => l.id)).toEqual([3]);
    expect(toast).not.toHaveBeenCalled();
  });

  it("carica elenco e occupazione dello stesso intervallo; se l'occupazione fallisce restano i lavori senza indicatori", async () => {
    const f = await monta({ occupazione: () => Promise.reject(new Error('rete')) });
    expect(api.elenco).toHaveBeenCalledWith('2026-12-14', '2026-12-20', { dipendenteId: null, clienteId: null });
    expect(api.occupazione).toHaveBeenCalledWith('2026-12-14', '2026-12-20', null);
    expect((f.nativeElement as HTMLElement).querySelectorAll('[data-testid="voce-lavoro"]').length).toBe(3);
    expect((f.nativeElement as HTMLElement).querySelectorAll('app-occupazione').length).toBe(0);
    expect(TestBed.inject(ToastController).create).not.toHaveBeenCalled();
  });

  it('griglia settimanale: occupazione per cella e per giorno, niente nel weekend senza lavori', async () => {
    const f = await monta({ largo: true });
    expect(testoOccupazione(trova(f, 'cella-10-2026-12-17'))).toEqual(['5/8']);
    expect(testoOccupazione(trova(f, 'cella-11-2026-12-17'))).toEqual(['3/8']);
    expect(testoOccupazione(trova(f, 'intestazione-2026-12-17'))).toEqual(['8/16']);
    expect(testoOccupazione(trova(f, 'cella-10-2026-12-16'))).toEqual(['0/8']);
    expect(testoOccupazione(trova(f, 'cella-11-2026-12-18'))).toEqual(['0/6']);
    // Sabato senza lavori: nessun indicatore; domenica con un lavoro di Luca sì (solo per lui).
    expect(testoOccupazione(trova(f, 'intestazione-2026-12-19'))).toEqual([]);
    expect(testoOccupazione(trova(f, 'cella-10-2026-12-19'))).toEqual([]);
    expect(testoOccupazione(trova(f, 'intestazione-2026-12-20'))).toEqual(['3/16']);
    expect(testoOccupazione(trova(f, 'cella-10-2026-12-20'))).toEqual(['3/8']);
    expect(testoOccupazione(trova(f, 'cella-11-2026-12-20'))).toEqual([]);
  });

  it('elenco sul telefono: squadra nell’intestazione e dipendenti con lavori o assenze sotto', async () => {
    const f = await monta();
    const giorni = [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="giorno-pianificazione"]')];
    expect(giorni.map((g) => testoOccupazione(g))).toEqual([['0/16 h'], ['0/16 h'], ['0/16 h'], ['8/16 h'], ['0/14 h'], [], ['3/16 h']]);

    const giovedi = trova(f, 'occupazione-dipendenti-2026-12-17')!;
    expect([...giovedi.querySelectorAll('[data-testid^="occupazione-dipendente-"]')].map((x) => x.textContent!.replace(/\s+/g, ' ').trim()))
      .toEqual(['Luca 5/8', 'Marco 3/8']);
    // Venerdì Marco ha solo un permesso; lunedì nessuno ha lavori né assenze.
    expect(testoOccupazione(trova(f, 'occupazione-dipendenti-2026-12-18'))).toEqual(['0/6']);
    expect(trova(f, 'occupazione-dipendenti-2026-12-14')).toBeNull();
  });

  it('vista mensile: navigazione tra i mesi, Oggi e vista ricordata', async () => {
    const f = await monta();
    const p = f.componentInstance;
    expect(p.vista()).toBe('settimana');

    await p.cambiaVista('mese');
    expect(localStorage.getItem(CHIAVE_VISTA)).toBe('mese');
    expect(p.titolo()).toBe('Dicembre 2026');
    expect(api.occupazione).toHaveBeenLastCalledWith('2026-11-30', '2027-01-03', null);
    expect(api.elenco).toHaveBeenLastCalledWith('2026-11-30', '2027-01-03', { dipendenteId: null, clienteId: null });

    await p.sposta(1);
    expect(p.titolo()).toBe('Gennaio 2027');
    expect(api.occupazione).toHaveBeenLastCalledWith('2026-12-28', '2027-01-31', null);
    await p.vaiAOggi();
    expect(p.titolo()).toBe('Dicembre 2026');

    // Dal mese (non corrente) alla settimana: quella che contiene il primo del mese.
    await p.sposta(1);
    await p.cambiaVista('settimana');
    expect(p.lunedi()).toBe('2026-12-28');
    // Dal mese corrente alla settimana: quella di oggi.
    await p.cambiaVista('mese');
    expect(p.titolo()).toBe('Dicembre 2026');
    await p.cambiaVista('mese');
    await p.vaiAOggi();
    await p.cambiaVista('settimana');
    expect(p.lunedi()).toBe('2026-12-14');

    await p.cambiaVista('mese');
    const di_nuovo = await monta();
    expect(di_nuovo.componentInstance.vista()).toBe('mese');
    expect(trova(di_nuovo, 'griglia-mese')).not.toBeNull();
  });

  it('griglia del mese: giorni fuori mese attenuati, oggi evidenziato, lavori e occupazione', async () => {
    localStorage.setItem(CHIAVE_VISTA, 'mese');
    const f = await monta();
    const riquadri = (f.nativeElement as HTMLElement).querySelectorAll('[data-testid^="giorno-mese-"]');
    expect(riquadri.length).toBe(35);
    expect(trova(f, 'giorno-mese-2026-11-30')!.classList).toContain('fuori');
    expect(trova(f, 'giorno-mese-2026-12-17')!.classList).toContain('oggi');
    expect(trova(f, 'giorno-mese-2026-12-17')!.querySelector('[data-testid="lavori-giorno"]')!.textContent).toBe('2 lavori');
    expect(testoOccupazione(trova(f, 'giorno-mese-2026-12-17'))).toEqual(['8/16']);
    expect(testoOccupazione(trova(f, 'giorno-mese-2026-12-19'))).toEqual([]);
    expect(testoOccupazione(trova(f, 'giorno-mese-2026-12-20'))).toEqual(['3/16']);
  });

  it('filtro cliente nel mese: conta solo i lavori del cliente, l’occupazione resta di tutti', async () => {
    localStorage.setItem(CHIAVE_VISTA, 'mese');
    const f = await monta();
    api.elenco.mockImplementation(async () => [lavoriSettimana[0]]);
    await f.componentInstance.filtraCliente(12);
    f.detectChanges();
    expect(api.elenco).toHaveBeenLastCalledWith('2026-11-30', '2027-01-03', { dipendenteId: null, clienteId: 12 });
    expect(api.occupazione).toHaveBeenLastCalledWith('2026-11-30', '2027-01-03', null);
    expect(trova(f, 'giorno-mese-2026-12-17')!.querySelector('[data-testid="lavori-giorno"]')!.textContent).toBe('1 lavoro');
    expect(testoOccupazione(trova(f, 'giorno-mese-2026-12-17'))).toEqual(['8/16']);
  });

  it('mese con filtro dipendente: ogni giorno mostra l’occupazione di quel dipendente', async () => {
    localStorage.setItem(CHIAVE_VISTA, 'mese');
    const f = await monta({
      occupazione: async (dal, al, dipendenteId) => {
        const tutto = occupazioneDi(dal, al, settimana);
        if (!dipendenteId) return tutto;
        return { giorni: tutto.giorni.map((g) => giorno(g.data, g.dipendenti.filter((d) => d.dipendenteId === dipendenteId))) };
      },
    });
    await f.componentInstance.filtraDipendente(10);
    f.detectChanges();
    expect(api.occupazione).toHaveBeenLastCalledWith('2026-11-30', '2027-01-03', 10);
    expect(testoOccupazione(trova(f, 'giorno-mese-2026-12-17'))).toEqual(['5/8']);
  });

  it('dal mese al giorno: tocco su giovedì 17 apre la sua settimana e ci scorre sul telefono', async () => {
    localStorage.setItem(CHIAVE_VISTA, 'mese');
    const f = await monta();
    await f.componentInstance.sposta(1);
    await f.componentInstance.sposta(-1);
    f.detectChanges();

    trova(f, 'giorno-mese-2026-12-17')!.click();
    await f.whenStable();
    await new Promise((r) => setTimeout(r));
    f.detectChanges();
    await new Promise((r) => setTimeout(r));
    const p = f.componentInstance;
    expect(p.vista()).toBe('settimana');
    expect(p.lunedi()).toBe('2026-12-14');
    expect(localStorage.getItem(CHIAVE_VISTA)).toBe('settimana');
    expect(api.elenco).toHaveBeenLastCalledWith('2026-12-14', '2026-12-20', { dipendenteId: null, clienteId: null });
    expect(Element.prototype.scrollIntoView).toHaveBeenCalled();
    const elemento = (Element.prototype.scrollIntoView as ReturnType<typeof vi.fn>).mock.contexts[0] as HTMLElement;
    expect(elemento.id).toBe('giorno-2026-12-17');
  });
});
