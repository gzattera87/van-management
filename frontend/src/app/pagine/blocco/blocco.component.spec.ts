import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { SbloccoService } from '../../core/sblocco.service';
import { UscitaService } from '../../core/uscita.service';

import { BloccoComponent } from './blocco.component';

describe('BloccoComponent', () => {
  const sblocco = { errore: signal(false), bloccato: signal(true), sblocca: vi.fn(async () => false) };
  const uscita = { esegui: vi.fn(async () => undefined) };

  beforeEach(() => {
    vi.clearAllMocks();
    sblocco.errore.set(false);
    TestBed.configureTestingModule({
      providers: [
        { provide: SbloccoService, useValue: sblocco },
        { provide: UscitaService, useValue: uscita },
      ],
    });
  });

  async function crea() {
    const f = TestBed.createComponent(BloccoComponent);
    await f.whenStable();
    const el = (id: string) => (f.nativeElement as HTMLElement).querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const tocca = async (id: string) => {
      el(id)!.click();
      await f.whenStable();
    };
    return { f, el, tocca };
  }

  it('all’apparire tenta lo sblocco automatico; "Sblocca" è un tentativo manuale', async () => {
    const { el, tocca } = await crea();
    expect(sblocco.sblocca).toHaveBeenCalledWith(false);
    expect(el('blocco-errore')).toBeNull();
    await tocca('blocco-sblocca');
    expect(sblocco.sblocca).toHaveBeenLastCalledWith(true);
  });

  it('mostra il messaggio di sblocco non riuscito', async () => {
    const { f, el } = await crea();
    sblocco.errore.set(true);
    await f.whenStable();
    expect(el('blocco-errore')!.textContent).toContain('Sblocco non riuscito: riprova');
  });

  it('"Esci dall’account" esegue l’uscita', async () => {
    const { tocca } = await crea();
    await tocca('blocco-esci');
    expect(uscita.esegui).toHaveBeenCalledOnce();
  });
});
