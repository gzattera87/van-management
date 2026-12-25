import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';

import { ArticoliService } from '../core/articoli.service';
import type { ArticoloSimile } from '../core/modelli';

import { ATTESA_SIMILI_MS, ArticoliSimiliComponent } from './articoli-simili.component';

const simile = (descrizione: string, attivo = true): ArticoloSimile => ({
  id: 7,
  codice: 'VAR0000000001',
  descrizione,
  categoria: 'Varie',
  prezzoListino: 12,
  attivo,
});

describe('ArticoliSimiliComponent', () => {
  let fixture: ComponentFixture<ArticoliSimiliComponent>;
  const api = { simili: vi.fn() };
  const el = () => fixture.nativeElement as HTMLElement;

  async function scrivi(testo: string, attesa = ATTESA_SIMILI_MS) {
    fixture.componentRef.setInput('descrizione', testo);
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(attesa);
    fixture.detectChanges();
  }

  beforeEach(async () => {
    vi.useFakeTimers();
    api.simili.mockReset();
    await TestBed.configureTestingModule({
      imports: [ArticoliSimiliComponent],
      providers: [provideRouter([]), { provide: ArticoliService, useValue: api }],
    }).compileComponents();
    fixture = TestBed.createComponent(ArticoliSimiliComponent);
  });

  afterEach(() => vi.useRealTimers());

  it("cerca una volta sola, dopo l'ultima battuta, e apre il simile in un'altra scheda", async () => {
    api.simili.mockResolvedValue([simile('Boiler Quick 20L', false)]);
    await scrivi('Boi', 100);
    await scrivi('Boiler Quik');
    expect(api.simili).toHaveBeenCalledTimes(1);
    expect(api.simili).toHaveBeenCalledWith('Boiler Quik');
    const link = el().querySelector('a')!;
    expect(link.getAttribute('href')).toBe('/gestione/articoli/7');
    expect(link.target).toBe('_blank');
    expect(el().textContent).toContain('VAR0000000001 · Boiler Quick 20L');
    expect(el().textContent).toContain('Varie');
    expect(el().textContent).toContain('Disattivato');
  });

  it('scarta la risposta in ritardo di un testo già cambiato', async () => {
    let rispondi!: (s: ArticoloSimile[]) => void;
    api.simili.mockReturnValueOnce(new Promise<ArticoloSimile[]>((r) => (rispondi = r)));
    api.simili.mockResolvedValueOnce([simile('Nuovo')]);
    await scrivi('Vecchio testo');
    await scrivi('Nuovo testo');
    rispondi([simile('Vecchio')]);
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();
    expect(el().textContent).toContain('Nuovo');
    expect(el().textContent).not.toContain('Vecchio');
  });

  it('non mostra nulla se la ricerca fallisce o il testo è troppo corto', async () => {
    api.simili.mockRejectedValueOnce(new Error('rete'));
    await scrivi('Doccino');
    expect(el().querySelector('[data-testid="articoli-simili"]')).toBeNull();
    await scrivi('Do');
    expect(api.simili).toHaveBeenCalledTimes(1);
  });
});
