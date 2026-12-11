import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { AlertController, ModalController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import { AssegnazioneLavoro, Dipendente, LavoroPianificato, Occupazione } from '../../core/modelli';
import { PianificazioneService, applicaSpostamento } from '../../core/pianificazione.service';
import { CHIAVE_VISTA, PianificazionePage } from './pianificazione.page';

const persone = [
  { id: 10, nome: 'Luca', cognome: 'Bianchi', registraOre: true, attivo: true },
  { id: 11, nome: 'Marco', cognome: 'Neri', registraOre: true, attivo: true },
  { id: 12, nome: 'Anna', cognome: 'Rossi', registraOre: true, attivo: true },
] as Dipendente[];

const assegnato = (dipendenteId: number, nome: string, extra: Partial<AssegnazioneLavoro> = {}): AssegnazioneLavoro =>
  ({ dipendenteId, nome, cognome: 'X', stato: 'DaFare', assente: false, interventoId: null, ...extra });
const lavoro = (id: number, data: string, dipendenti: AssegnazioneLavoro[], extra: Partial<LavoroPianificato> = {}): LavoroPianificato => ({
  id, data, oraInizio: null, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 12',
  indirizzoEtichetta: null, note: null, stato: 'Pianificato', minutiPrevisti: 180, attivita: [], dipendenti, ...extra,
});

/** Giovedì 17 dicembre 2026 ("oggi"): un lavoro di Luca, uno di squadra, uno annullato e uno già svolto. */
const lavori = [
  lavoro(1, '2026-12-17', [assegnato(10, 'Luca')]),
  lavoro(2, '2026-12-17', [assegnato(10, 'Luca'), assegnato(11, 'Marco')]),
  lavoro(3, '2026-12-17', [assegnato(10, 'Luca')], { stato: 'Annullato' }),
  lavoro(4, '2026-12-17', [assegnato(11, 'Marco', { stato: 'Svolto', interventoId: 99 })]),
];
const vuota: Occupazione = { giorni: [] };

describe('PianificazionePage: trascinamento', () => {
  let api: { elenco: ReturnType<typeof vi.fn>; occupazione: ReturnType<typeof vi.fn>; sposta: ReturnType<typeof vi.fn> };
  let toast: ReturnType<typeof vi.fn>;
  let alert: ReturnType<typeof vi.fn>;
  let modale: ReturnType<typeof vi.fn>;
  let ruoloAlert: string;

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 17, 10));
    localStorage.removeItem(CHIAVE_VISTA);
    ruoloAlert = 'confirm';
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.removeItem(CHIAVE_VISTA);
  });

  async function monta(largo: boolean): Promise<ComponentFixture<PianificazionePage>> {
    window.matchMedia = vi.fn(() => ({
      matches: largo, addEventListener: () => undefined, removeEventListener: () => undefined,
    })) as unknown as typeof window.matchMedia;
    api = {
      elenco: vi.fn(async () => lavori),
      occupazione: vi.fn(async () => vuota),
      sposta: vi.fn(async (id: number, req) => applicaSpostamento(lavori.find((l) => l.id === id)!, req, { nome: 'Anna', cognome: 'Rossi' })),
    };
    toast = vi.fn(async () => ({ present: async () => undefined }));
    alert = vi.fn(async () => ({ present: async () => undefined, onDidDismiss: async () => ({ role: ruoloAlert }) }));
    modale = vi.fn(async () => ({ present: async () => undefined, onWillDismiss: async () => ({ role: 'annullato' }) }));
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [PianificazionePage],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: AnagraficheService, useValue: { dipendenti: async () => persone } },
        { provide: ClientiService, useValue: { clienti: signal([]), carica: async () => undefined } },
        { provide: ModalController, useValue: { create: modale } },
        { provide: ToastController, useValue: { create: toast } },
        { provide: AlertController, useValue: { create: alert } },
      ],
    }).compileComponents();
    const f = TestBed.createComponent(PianificazionePage);
    await f.componentInstance.ionViewWillEnter();
    await f.whenStable();
    f.detectChanges();
    return f;
  }

  /** Simula il rilascio di un lavoro da un contenitore a un altro (`cdkDropListDropped` del contenitore di destinazione). */
  async function rilascia(f: ComponentFixture<PianificazionePage>, destinazione: string, lavoroId: number, da: object, a: object, dipendenteId?: number) {
    const el = f.debugElement.query(By.css(`[data-testid="${destinazione}"]`));
    expect(el, destinazione).not.toBeNull();
    el.triggerEventHandler('cdkDropListDropped', {
      item: { data: { lavoro: lavori.find((l) => l.id === lavoroId), dipendenteId } },
      previousContainer: { data: da }, container: { data: a },
    });
    await f.whenStable();
    f.detectChanges();
  }

  it('griglia: rilasciare su un’altra cella chiama sposta con data e dipendenti', async () => {
    const f = await monta(true);
    await rilascia(f, 'cella-12-2026-12-18', 1, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-18', dipendenteId: 12 }, 10);
    expect(api.sposta).toHaveBeenCalledWith(1, { data: '2026-12-18', daDipendenteId: 10, aDipendenteId: 12 });
    expect(alert).not.toHaveBeenCalled();
    expect(f.componentInstance.lavori().find((l) => l.id === 1)).toMatchObject({
      data: '2026-12-18', dipendenti: [{ dipendenteId: 12, nome: 'Anna' }],
    });
    expect(toast).toHaveBeenCalledWith(expect.objectContaining({ message: 'Lavoro spostato' }));
    expect(api.occupazione).toHaveBeenCalledTimes(2); // dopo lo spostamento si ricarica solo l'occupazione
    expect(api.elenco).toHaveBeenCalledTimes(1);
  });

  it('rilasciare sulla stessa cella non fa nulla', async () => {
    const f = await monta(true);
    await rilascia(f, 'cella-10-2026-12-17', 1, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-17', dipendenteId: 10 }, 10);
    expect(api.sposta).not.toHaveBeenCalled();
  });

  it('lavoro di squadra: la conferma nomina i colleghi se cambia il giorno, e annullandola non si chiama sposta', async () => {
    const f = await monta(true);
    ruoloAlert = 'cancel';
    await rilascia(f, 'cella-10-2026-12-18', 2, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-18', dipendenteId: 10 }, 10);
    expect(alert).toHaveBeenCalledWith(expect.objectContaining({ message: 'Il lavoro si sposta anche per Marco' }));
    expect(api.sposta).not.toHaveBeenCalled();
    expect(f.componentInstance.lavori().find((l) => l.id === 2)!.data).toBe('2026-12-17');

    ruoloAlert = 'confirm';
    await rilascia(f, 'cella-10-2026-12-18', 2, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-18', dipendenteId: 10 }, 10);
    expect(api.sposta).toHaveBeenCalledWith(2, { data: '2026-12-18' });
  });

  it('lavoro di squadra: il cambio di sola persona non chiede conferma', async () => {
    const f = await monta(true);
    await rilascia(f, 'cella-12-2026-12-17', 2, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-17', dipendenteId: 12 }, 10);
    expect(alert).not.toHaveBeenCalled();
    expect(api.sposta).toHaveBeenCalledWith(2, { data: '2026-12-17', daDipendenteId: 10, aDipendenteId: 12 });
  });

  it('Annulla nell’avviso invia lo spostamento inverso senza nuova conferma', async () => {
    const f = await monta(true);
    await rilascia(f, 'cella-12-2026-12-18', 1, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-18', dipendenteId: 12 }, 10);
    const { buttons } = toast.mock.calls[0][0] as { buttons: { text: string; handler: () => void }[] };
    expect(buttons[0].text).toBe('Annulla');
    buttons[0].handler();
    await f.whenStable();
    expect(api.sposta).toHaveBeenLastCalledWith(1, { data: '2026-12-17', daDipendenteId: 12, aDipendenteId: 10 });
    expect(alert).not.toHaveBeenCalled();
  });

  it('un rifiuto del server mostra il motivo e ricarica la settimana', async () => {
    const f = await monta(true);
    api.sposta.mockRejectedValue(new HttpErrorResponse({ status: 409, error: { title: 'La pianificazione è cambiata: ricarica la settimana' } }));
    await rilascia(f, 'cella-12-2026-12-18', 1, { data: '2026-12-17', dipendenteId: 10 }, { data: '2026-12-18', dipendenteId: 12 }, 10);
    expect(toast).toHaveBeenCalledWith(expect.objectContaining({ color: 'danger' }));
    expect(api.elenco).toHaveBeenCalledTimes(2);
    expect(f.componentInstance.spostando()).toBe(false);
  });

  it('le celle di chi è già assegnato non accettano il rilascio, tranne quella di partenza', async () => {
    const f = await monta(true);
    const ammette = f.componentInstance.ammette;
    const drag = { data: { lavoro: lavori[1], dipendenteId: 10 } } as never;
    const cella = (dipendenteId: number) => ({ data: { data: '2026-12-18', dipendenteId } }) as never;
    expect(ammette(drag, cella(11))).toBe(false);
    expect(ammette(drag, cella(10))).toBe(true);
    expect(ammette(drag, cella(12))).toBe(true);
  });

  it('solo i lavori trascinabili hanno l’attributo di accessibilità e il trascinamento attivo', async () => {
    const f = await monta(true);
    const voci = [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="voce-griglia"]')];
    // Lavori 1 e 2 (nella riga di Luca e di Marco) sì; annullato (3) e svolto (4) no.
    const conAttributo = voci.filter((v) => v.getAttribute('aria-description') === 'Trascina per spostare');
    expect(voci.length).toBe(5);
    expect(conAttributo.length).toBe(3);
    expect(voci.filter((v) => v.classList.contains('cdk-drag-disabled')).length).toBe(2);
  });

  it('durante l’anteprima nulla è trascinabile', async () => {
    const f = await monta(true);
    f.componentInstance.anteprima.set({ proposte: [], nonCollocate: [], occupazione: vuota } as never);
    f.detectChanges();
    const voci = [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="voce-griglia"]')];
    expect(voci.every((v) => !v.hasAttribute('aria-description'))).toBe(true);
  });

  it('un tocco senza trascinamento apre il modulo; il click subito dopo un rilascio no', async () => {
    const f = await monta(true);
    const voce = () => (f.nativeElement as HTMLElement).querySelector<HTMLElement>('[data-testid="voce-griglia"]')!;
    voce().click();
    await f.whenStable();
    expect(modale).toHaveBeenCalledTimes(1);

    f.componentInstance.finisciTrascinamento();
    voce().click();
    await f.whenStable();
    expect(modale).toHaveBeenCalledTimes(1);

    await new Promise((r) => setTimeout(r, 350));
    voce().click();
    await f.whenStable();
    expect(modale).toHaveBeenCalledTimes(2);
  });

  it('telefono: rilasciare sul gruppo di un altro giorno o sulla barra cambia solo la data', async () => {
    const f = await monta(false);
    await rilascia(f, 'gruppo-2026-12-18', 1, { data: '2026-12-17' }, { data: '2026-12-18' });
    expect(api.sposta).toHaveBeenLastCalledWith(1, { data: '2026-12-18' });
    expect(alert).not.toHaveBeenCalled(); // un solo assegnato: nessuna conferma

    await rilascia(f, 'barra-2026-12-20', 1, { data: '2026-12-17' }, { data: '2026-12-20' });
    expect(api.sposta).toHaveBeenLastCalledWith(1, { data: '2026-12-20' });
    expect(api.sposta).toHaveBeenCalledTimes(2);
  });

  it('telefono: il lavoro di squadra chiede conferma nominando tutti gli assegnati', async () => {
    const f = await monta(false);
    ruoloAlert = 'cancel';
    await rilascia(f, 'gruppo-2026-12-18', 2, { data: '2026-12-17' }, { data: '2026-12-18' });
    expect(alert).toHaveBeenCalledWith(expect.objectContaining({ message: 'Il lavoro si sposta per Luca e Marco' }));
    expect(api.sposta).not.toHaveBeenCalled();
  });

  it('telefono: la barra dei 7 giorni compare solo durante il trascinamento; le voci hanno l’attributo', async () => {
    const f = await monta(false);
    const barra = (f.nativeElement as HTMLElement).querySelector<HTMLElement>('[data-testid="barra-giorni"]')!;
    expect([...barra.children].map((c) => c.textContent!.trim())).toEqual(['Lun 14', 'Mar 15', 'Mer 16', 'Gio 17', 'Ven 18', 'Sab 19', 'Dom 20']);
    expect(barra.classList).not.toContain('attiva');
    f.componentInstance.trascinando.set(true);
    f.detectChanges();
    expect(barra.classList).toContain('attiva');
    f.componentInstance.finisciTrascinamento();
    f.detectChanges();
    expect(barra.classList).not.toContain('attiva');

    const voci = [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="voce-lavoro"]')];
    expect(voci.filter((v) => v.getAttribute('aria-description') === 'Trascina per spostare').length).toBe(2);
  });
});
