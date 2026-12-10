import { TestBed } from '@angular/core/testing';
import { AlertController, ModalController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AgendaService } from '../../core/agenda.service';
import { ModaleCalendario } from './modale-calendario';

const link = {
  url: 'https://api.test/calendario/abc.ics', webcalUrl: 'webcal://api.test/calendario/abc.ics',
  googleUrl: 'https://calendar.google.com/calendar/render?cid=abc',
};

describe('ModaleCalendario', () => {
  const api = {
    linkCalendario: vi.fn(async () => link),
    rigeneraCalendario: vi.fn(async () => ({ ...link, url: 'https://api.test/calendario/nuovo.ics' })),
  };
  let ruolo = 'destructive';
  const alert = { create: vi.fn(async () => ({ present: async () => undefined, onDidDismiss: async () => ({ role: ruolo }) })) };
  const toast = { create: vi.fn(async () => ({ present: async () => undefined })) };
  const copiati = vi.fn(async () => undefined);

  async function monta() {
    await TestBed.configureTestingModule({
      imports: [ModaleCalendario],
      providers: [
        provideIonicAngular(),
        { provide: AgendaService, useValue: api },
        { provide: AlertController, useValue: alert },
        { provide: ToastController, useValue: toast },
        { provide: ModalController, useValue: { dismiss: vi.fn() } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleCalendario);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { m: fixture.componentInstance, el: fixture.nativeElement as HTMLElement };
  }

  beforeEach(() => {
    vi.clearAllMocks();
    ruolo = 'destructive';
    Object.defineProperty(navigator, 'clipboard', { value: { writeText: copiati }, configurable: true });
  });

  it('offre iscrizione, Google Calendar e le istruzioni', async () => {
    const { el } = await monta();
    const href = (id: string) => {
      const b = el.querySelector(`[data-testid="${id}"]`) as HTMLElement & { href?: string };
      return b.href ?? b.getAttribute('href');
    };
    expect(href('iscriviti')).toBe(link.webcalUrl);
    expect(href('google-calendar')).toBe(link.googleUrl);
    expect(el.textContent).toContain('fino a un giorno');
    expect(el.textContent).toContain('avvisi');
  });

  it('copia il link', async () => {
    const { m } = await monta();
    await m.copia();
    expect(copiati).toHaveBeenCalledWith(link.url);
  });

  it('rigenera solo dopo la conferma', async () => {
    const { m } = await monta();
    ruolo = 'cancel';
    await m.rigenera();
    expect(api.rigeneraCalendario).not.toHaveBeenCalled();

    ruolo = 'destructive';
    await m.rigenera();
    expect(m.link()!.url).toBe('https://api.test/calendario/nuovo.ics');
  });
});
