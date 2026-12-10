import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { SbloccoService } from '../../core/sblocco.service';
import { UscitaService } from '../../core/uscita.service';

import { BloccoComponent } from './blocco.component';

describe('BloccoComponent', () => {
  const sblocco = { errore: signal(false), bloccato: signal(true), sblocca: vi.fn(async () => false) };
  const uscita = { contaNonInviati: vi.fn(async () => 0), esegui: vi.fn(async () => undefined) };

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

  it('con interventi in coda chiede conferma e "Annulla" lascia la schermata bloccata', async () => {
    uscita.contaNonInviati.mockResolvedValueOnce(2);
    const { el, tocca } = await crea();
    await tocca('blocco-esci');
    expect(el('blocco-conferma')!.textContent).toContain('2 interventi non ancora inviati andranno persi');
    await tocca('blocco-annulla');
    expect(el('blocco-conferma')).toBeNull();
    expect(el('blocco-sblocca')).not.toBeNull();
    expect(uscita.esegui).not.toHaveBeenCalled();
    expect(sblocco.bloccato()).toBe(true);
  });

  it('"Esci comunque" esegue l’uscita', async () => {
    uscita.contaNonInviati.mockResolvedValueOnce(1);
    const { tocca } = await crea();
    await tocca('blocco-esci');
    await tocca('blocco-esci-comunque');
    expect(uscita.esegui).toHaveBeenCalledOnce();
  });

  it('senza interventi in coda esce subito', async () => {
    const { tocca } = await crea();
    await tocca('blocco-esci');
    expect(uscita.esegui).toHaveBeenCalledOnce();
  });
});
