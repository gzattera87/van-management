import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { ConnessioneService } from '../../core/connessione.service';
import type { Invito } from '../../core/modelli';

import { InvitoDipendente } from './invito-dipendente';

const invito: Invito = {
  id: 1,
  link: 'https://app.test/invito/abc',
  scadeIl: '2026-12-18T09:00:00Z',
  creatoIl: '2026-12-11T09:00:00Z',
  creatoDaNome: 'Mario Rossi',
};

describe('InvitoDipendente', () => {
  const api = { invito: vi.fn(), generaInvito: vi.fn(), revocaInvito: vi.fn() };
  const toast = { create: vi.fn(() => Promise.resolve({ present: () => Promise.resolve() })) };
  const scritto = vi.fn(() => Promise.resolve());
  const online = signal(true);

  async function monta(esistente: Invito | null) {
    api.invito.mockResolvedValue(esistente);
    await TestBed.configureTestingModule({
      imports: [InvitoDipendente],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: api },
        { provide: ToastController, useValue: toast },
        { provide: ConnessioneService, useValue: { online } },
        { provide: AziendaCorrenteService, useValue: { corrente: () => ({ ragioneSociale: 'Verde Brianza' }) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(InvitoDipendente);
    fixture.componentRef.setInput('dipendenteId', 7);
    const el = fixture.nativeElement as HTMLElement;
    const aggiorna = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      await new Promise((r) => setTimeout(r, 20));
      fixture.detectChanges();
    };
    await aggiorna();
    const trova = (id: string) => el.querySelector<HTMLElement & { disabled?: boolean }>(`[data-testid="${id}"]`);
    return { c: fixture.componentInstance, el, trova, aggiorna };
  }

  beforeEach(() => {
    vi.clearAllMocks();
    online.set(true);
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: scritto } });
    Object.defineProperty(navigator, 'share', { configurable: true, value: undefined });
  });

  it('mostra l’invito esistente con QR code e scadenza, senza generarne uno', async () => {
    const { trova, el } = await monta(invito);

    expect(api.invito).toHaveBeenCalledWith(7);
    expect(api.generaInvito).not.toHaveBeenCalled();
    expect(trova('link-invito')?.textContent).toContain(invito.link);
    expect(el.textContent).toContain('Valido fino al 18/12');
    const src = trova('qr-invito')?.getAttribute('src') ?? '';
    expect(src.startsWith('data:image/svg+xml')).toBe(true);
    expect(decodeURIComponent(src)).toContain('<svg');
  });

  it('genera l’invito al tocco', async () => {
    api.generaInvito.mockResolvedValue(invito);
    const { trova, aggiorna } = await monta(null);

    trova('genera-invito')!.click();
    await aggiorna();

    expect(api.generaInvito).toHaveBeenCalledWith(7);
    expect(trova('qr-invito')).not.toBeNull();
  });

  it('senza condivisione di sistema copia il link e avvisa', async () => {
    const { c } = await monta(invito);

    await c.condividi();

    expect(scritto).toHaveBeenCalledWith(invito.link);
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Link copiato' }));
  });

  it('condivide con il testo dell’azienda e il link', async () => {
    const share = vi.fn(() => Promise.resolve());
    Object.defineProperty(navigator, 'share', { configurable: true, value: share });
    const { c } = await monta(invito);

    await c.condividi();

    expect(share).toHaveBeenCalledWith(
      expect.objectContaining({ text: 'Ti invito a entrare in Verde Brianza su green-sheets', url: invito.link }),
    );
    expect(scritto).not.toHaveBeenCalled();
  });

  it('dopo la revoca torna al pulsante di invito', async () => {
    api.revocaInvito.mockResolvedValue(null);
    const { trova, aggiorna } = await monta(invito);

    trova('revoca-invito')!.click();
    await aggiorna();

    expect(api.revocaInvito).toHaveBeenCalledWith(7);
    expect(trova('qr-invito')).toBeNull();
    expect(trova('genera-invito')).not.toBeNull();
  });

  it('offline non chiama l’API e spiega il motivo', async () => {
    online.set(false);
    const { trova, el } = await monta(null);

    expect(api.invito).not.toHaveBeenCalled();
    expect(el.textContent).toContain("Serve la connessione per creare l'invito");
    expect(trova('genera-invito')!.disabled).toBe(true);
  });
});
