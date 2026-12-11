import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { AlertController, ModalController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import { Dipendente, LavoroDaFare, Occupazione, PropostaSimulazione, Simulazione } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { CHIAVE_VISTA, PianificazionePage } from './pianificazione.page';

const persone = [{ id: 10, nome: 'Luca', cognome: 'Bianchi', registraOre: true, attivo: true }] as Dipendente[];

const voce = (id: number, descrizione: string, extra: Partial<LavoroDaFare> = {}) => ({
  id, descrizione, clienteNome: 'Giulia Verdi', indirizzo: 'Via Roma 12', indirizzoEtichetta: null, tipoAttivitaNome: 'Potatura',
  dipendentePreferitoNome: null, stimaMinuti: 1200, nonPrimaDel: null, entroIl: null, stato: 'DaPianificare', minutiPianificati: 0,
  minutiResidui: 1200, minutiOltre: 0, stima: false, scaduta: false, ...extra,
}) as LavoroDaFare;

const proposta = (data: string, minuti: number, extra: Partial<PropostaSimulazione> = {}): PropostaSimulazione => ({
  lavoroDaFareId: 7, descrizione: 'Rifacimento prato', clienteId: 12, clienteNome: 'Giulia Verdi', indirizzo: 'Via Roma 12', data,
  oraInizio: '08:00:00', dipendenteId: 10, minuti, ordine: 0, segnalazioni: [], ...extra,
});

const occupazione = (giorni: [string, number][]): Occupazione => ({
  giorni: giorni.map(([data, minuti]) => ({
    data, minutiPianificati: minuti, minutiCapienza: 480, stima: false,
    dipendenti: [{
      dipendenteId: 10, minutiPianificati: minuti, minutiCapienza: 480, stima: false, assenteGiornata: false, minutiAssenza: 0, oreGiornata: 8,
    }],
  })),
});

/** "Oggi" è giovedì 17 dicembre 2026. */
const simulazione: Simulazione = {
  dal: '2026-12-17', al: '2026-12-18',
  proposte: [proposta('2026-12-17', 240, { segnalazioni: ['NonAlPreferito', 'Scaduta'] }), proposta('2026-12-18', 120)],
  nonCollocate: [{ lavoroDaFareId: 8, descrizione: 'Siepe', minutiNonCollocati: 180, motivo: 'CapienzaInsufficiente' }],
  occupazione: occupazione([['2026-12-17', 240], ['2026-12-18', 120]]),
};

describe('PianificazionePage: lista lavori e simulazione', () => {
  const api = {
    elenco: vi.fn(async () => []),
    occupazione: vi.fn(async () => occupazione([['2026-12-17', 0], ['2026-12-18', 0]])),
    voci: vi.fn(async (_f?: unknown): Promise<LavoroDaFare[]> => []),
    simula: vi.fn(async () => simulazione),
    confermaSimulazione: vi.fn(async (_p: unknown) => [{}]),
  };
  let risposta = 'destructive';
  const alert = { create: vi.fn(async () => ({ present: async () => undefined, onDidDismiss: async () => ({ role: risposta }) })) };
  const toast = { create: vi.fn(async (_o: unknown) => ({ present: async () => undefined })) };

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 17, 10));
    localStorage.removeItem(CHIAVE_VISTA);
    vi.clearAllMocks();
    risposta = 'destructive';
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.removeItem(CHIAVE_VISTA);
  });

  async function monta(largo = true): Promise<ComponentFixture<PianificazionePage>> {
    window.matchMedia = vi.fn(() => ({
      matches: largo, addEventListener: () => undefined, removeEventListener: () => undefined,
    })) as unknown as typeof window.matchMedia;
    await TestBed.configureTestingModule({
      imports: [PianificazionePage],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: AnagraficheService, useValue: { dipendenti: async () => persone } },
        { provide: ClientiService, useValue: { clienti: signal([]), carica: async () => undefined } },
        { provide: ModalController, useValue: {} },
        { provide: AlertController, useValue: alert },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
    const f = TestBed.createComponent(PianificazionePage);
    await f.componentInstance.ionViewWillEnter();
    await aggiorna(f);
    return f;
  }

  async function aggiorna(f: ComponentFixture<PianificazionePage>) {
    f.detectChanges();
    await f.whenStable();
    f.detectChanges();
  }

  const trova = (f: ComponentFixture<PianificazionePage>, testid: string) =>
    (f.nativeElement as HTMLElement).querySelector<HTMLElement>(`[data-testid="${testid}"]`);
  const tutti = (f: ComponentFixture<PianificazionePage>, testid: string) =>
    [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLElement>(`[data-testid="${testid}"]`)];
  const testo = (el: HTMLElement | null) => el?.textContent!.replace(/\s+/g, ' ').trim();
  const occupazioneCella = (f: ComponentFixture<PianificazionePage>, data: string) =>
    testo(trova(f, `cella-10-${data}`)!.querySelector<HTMLElement>('app-occupazione .testo'));

  it('lista: nell’ordine ricevuto, con avanzamento, badge Scaduta e ore oltre la stima; filtro "Chiuse"', async () => {
    localStorage.setItem(CHIAVE_VISTA, 'lista');
    api.voci.mockResolvedValueOnce([
      voce(1, 'Presto', { entroIl: '2026-12-10', scaduta: true, minutiPianificati: 480, minutiResidui: 720, stato: 'InParte' }),
      voce(2, 'Tardi', { entroIl: '2026-12-23', minutiPianificati: 1440, minutiResidui: 0, minutiOltre: 240, stato: 'Pianificato' }),
      voce(3, 'Senza scadenza'),
    ]);
    const f = await monta();
    await aggiorna(f);

    expect(trova(f, 'griglia')).toBeNull();
    expect(trova(f, 'simula-settimana')).toBeNull();
    expect(api.elenco).not.toHaveBeenCalled();
    expect(api.voci).toHaveBeenCalledWith({ stato: 'aperte', clienteId: null, dipendenteId: null });
    const voci = tutti(f, 'voce-lista');
    expect(voci.map((v) => v.querySelector('h2')!.textContent)).toEqual(['Presto', 'Tardi', 'Senza scadenza']);
    expect(voci.map((v) => testo(v.querySelector<HTMLElement>('app-occupazione .testo')))).toEqual(['8/20 h', '24/20 h', '0/20 h']);
    expect(voci.map((v) => !!v.querySelector('[data-testid="voce-scaduta"]'))).toEqual([true, false, false]);
    expect(testo(voci[1].querySelector<HTMLElement>('[data-testid="voce-oltre"]'))).toBe('4 h oltre la stima');

    api.voci.mockResolvedValueOnce([voce(4, 'Vecchio', { stato: 'Chiuso' })]);
    const filtro = trova(f, 'lista-filtro-stato')!;
    filtro.dispatchEvent(new CustomEvent('ionChange', { detail: { value: 'chiuse' } }));
    await aggiorna(f);
    expect(api.voci).toHaveBeenLastCalledWith({ stato: 'chiuse', clienteId: null, dipendenteId: null });
    expect(tutti(f, 'voce-lista').map((v) => testo(v.querySelector<HTMLElement>('[data-testid="voce-stato"]')))).toEqual(['Chiuso']);
    expect(localStorage.getItem(CHIAVE_VISTA)).toBe('lista');
  });

  it('anteprima: proposte con segnalazioni, occupazione risultante, non collocati ed esclusione', async () => {
    const f = await monta();
    await f.componentInstance.simula();
    await aggiorna(f);

    expect(api.simula).toHaveBeenCalledWith('2026-12-14');
    expect(tutti(f, 'proposta').length).toBe(2);
    expect(testo(tutti(f, 'proposta')[0])).toContain('Proposta');
    expect(testo(tutti(f, 'proposta')[0])).toContain('Non al preferito');
    expect(testo(trova(f, 'riepilogo'))).toBe('2 proposte · 6 h');
    expect(testo(trova(f, 'non-collocate'))).toContain('Siepe · 3 h · Capienza insufficiente');
    expect(occupazioneCella(f, '2026-12-17')).toBe('4/8');
    expect(trova(f, 'nuovo-lavoro')).toBeNull();

    tutti(f, 'proposta')[0].click();
    await aggiorna(f);
    expect(occupazioneCella(f, '2026-12-17')).toBe('0/8');
    expect(testo(tutti(f, 'proposta')[0])).toContain('Esclusa');
    expect(testo(trova(f, 'riepilogo'))).toBe('1 proposta · 2 h');

    tutti(f, 'proposta')[0].click();
    await aggiorna(f);
    expect(occupazioneCella(f, '2026-12-17')).toBe('4/8');
  });

  it('anteprima sul telefono: le proposte sotto il loro giorno', async () => {
    const f = await monta(false);
    await f.componentInstance.simula();
    await aggiorna(f);
    expect(tutti(f, 'proposta').map((p) => testo(p.querySelector('strong')))).toEqual([
      '8:00 · Giulia Verdi · Luca', '8:00 · Giulia Verdi · Luca',
    ]);
  });

  it('Scarta toglie l’anteprima senza confermare nulla', async () => {
    const f = await monta();
    await f.componentInstance.simula();
    await aggiorna(f);

    trova(f, 'scarta-proposta')!.click();
    await aggiorna(f);

    expect(trova(f, 'barra-anteprima')).toBeNull();
    expect(tutti(f, 'proposta')).toEqual([]);
    expect(occupazioneCella(f, '2026-12-17')).toBe('0/8');
    expect(api.confermaSimulazione).not.toHaveBeenCalled();
  });

  it('Conferma invia solo le proposte incluse e ricarica la settimana', async () => {
    const f = await monta();
    await f.componentInstance.simula();
    f.componentInstance.alterna(0);
    api.elenco.mockClear();

    await f.componentInstance.conferma();
    await aggiorna(f);

    expect(api.confermaSimulazione).toHaveBeenCalledWith([
      { lavoroDaFareId: 7, data: '2026-12-18', oraInizio: '08:00:00', dipendenteId: 10, minuti: 120 },
    ]);
    expect(api.elenco).toHaveBeenCalledWith('2026-12-14', '2026-12-20', { dipendenteId: null, clienteId: null });
    expect(trova(f, 'barra-anteprima')).toBeNull();
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: '1 lavoro pianificato' }));
  });

  it('senza proposte lo dice, con i non collocati', async () => {
    api.simula.mockResolvedValueOnce({ ...simulazione, proposte: [] });
    const f = await monta();
    await f.componentInstance.simula();
    await aggiorna(f);
    expect(testo(trova(f, 'nessuna-proposta'))).toBe('Nessun lavoro da proporre per questa settimana');
    expect(trova(f, 'non-collocate')).not.toBeNull();
    expect(trova(f, 'conferma-proposta')).toBeNull();
  });

  it('cambiando settimana o vista l’anteprima si chiude solo dopo conferma', async () => {
    const f = await monta();
    const p = f.componentInstance;
    await p.simula();

    risposta = 'cancel';
    await p.sposta(1);
    await p.cambiaVista('mese');
    await p.filtraDipendente(10);
    expect([p.lunedi(), p.vista(), p.dipendenteId(), !!p.anteprima()]).toEqual(['2026-12-14', 'settimana', null, true]);

    risposta = 'destructive';
    await p.sposta(1);
    expect([p.lunedi(), p.anteprima()]).toEqual(['2026-12-21', null]);
    expect(alert.create).toHaveBeenCalledTimes(4);
  });

  it('con un 409 alla conferma avvisa e permette di rilanciare la simulazione', async () => {
    const titolo = 'La lista lavori è cambiata: rilancia la simulazione';
    api.confermaSimulazione.mockRejectedValueOnce(new HttpErrorResponse({ status: 409, error: { title: titolo } }));
    const f = await monta();
    await f.componentInstance.simula();
    await f.componentInstance.conferma();
    await aggiorna(f);

    expect(testo(trova(f, 'conflitto'))).toBe(titolo);
    expect(trova(f, 'conferma-proposta')).toBeNull();

    trova(f, 'rilancia-simulazione')!.click();
    await aggiorna(f);
    await new Promise((r) => setTimeout(r));
    await aggiorna(f);
    expect(api.simula).toHaveBeenCalledTimes(2);
    expect(trova(f, 'conflitto')).toBeNull();
    expect(trova(f, 'conferma-proposta')).not.toBeNull();
  });

  it('durante la simulazione i filtri non si possono cambiare', async () => {
    const f = await monta();
    const p = f.componentInstance;
    let arriva!: (s: Simulazione) => void;
    api.simula.mockImplementationOnce(() => new Promise<Simulazione>((r) => (arriva = r)));
    const inCorso = p.simula();
    await new Promise((r) => setTimeout(r));

    await p.filtraDipendente(10);
    arriva(simulazione);
    await inCorso;

    expect([p.dipendenteId(), !!p.anteprima()]).toEqual([null, true]);
  });

  it('durante la conferma non si cambia settimana né vista e non si chiede di scartare', async () => {
    const f = await monta();
    const p = f.componentInstance;
    await p.simula();
    let arriva!: (v: object[]) => void;
    api.confermaSimulazione.mockImplementationOnce(() => new Promise<object[]>((r) => (arriva = r)));
    const inCorso = p.conferma();

    await p.sposta(1);
    await p.cambiaVista('mese');
    await p.filtraDipendente(10);
    expect([p.lunedi(), p.vista(), p.dipendenteId(), !!p.anteprima()]).toEqual(['2026-12-14', 'settimana', null, true]);
    expect(alert.create).not.toHaveBeenCalled();

    arriva([{}]);
    await inCorso;
    expect(p.anteprima()).toBeNull();
  });

  it('passando dalla lista si ritrova lo stesso mese', async () => {
    const f = await monta();
    const p = f.componentInstance;
    await p.cambiaVista('mese');
    for (let i = 0; i < 12; i++) await p.sposta(1);

    await p.cambiaVista('lista');
    await p.cambiaVista('mese');
    expect(p.meseCorrente()).toBe('2027-12-01');

    await p.cambiaVista('lista');
    await p.cambiaVista('settimana');
    expect(p.lunedi()).toBe('2027-11-29');
  });
});
