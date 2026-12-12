import { TestBed } from '@angular/core/testing';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AdminAssenzeService, AssenzeService } from '../../core/assenze.service';
import { EsitoAssenza, ModuloAssenza } from './modulo-assenza';

describe('ModuloAssenza', () => {
  it('salva() crea l\'assenza del giorno ed emette l\'esito', async () => {
    const create = [{ id: 1, data: '2026-12-10', tipo: 'Maltempo', giornataIntera: true, minuti: null, note: null }];
    const crea = vi.fn(async () => create);
    await TestBed.configureTestingModule({
      imports: [ModuloAssenza],
      providers: [provideIonicAngular(), { provide: AssenzeService, useValue: { crea } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModuloAssenza);
    fixture.componentRef.setInput('data', '2026-12-10');
    fixture.detectChanges();
    const modulo = fixture.componentInstance;
    const esiti: EsitoAssenza[] = [];
    modulo.esito.subscribe((e) => esiti.push(e));

    modulo.tipo.set('Maltempo');
    modulo.note = '  pioggia ';
    await modulo.salva();

    expect(crea).toHaveBeenCalledWith({ dal: '2026-12-10', al: null, tipo: 'Maltempo', giornataIntera: true, minuti: null, note: 'pioggia' });
    expect(esiti).toEqual([{ ruolo: 'salvato', dato: create }]);
  });

  describe('per conto di un\'altra persona', () => {
    const personale = { crea: vi.fn(async () => []), modifica: vi.fn(async () => ({})), elimina: vi.fn(async () => undefined) };
    const admin = { crea: vi.fn(async () => []), modifica: vi.fn(async () => ({})), elimina: vi.fn(async () => undefined) };

    async function monta(dati: Record<string, unknown>) {
      TestBed.resetTestingModule();
      await TestBed.configureTestingModule({
        imports: [ModuloAssenza],
        providers: [provideIonicAngular(), { provide: AssenzeService, useValue: personale }, { provide: AdminAssenzeService, useValue: admin }],
      }).compileComponents();
      const fixture = TestBed.createComponent(ModuloAssenza);
      for (const [k, v] of Object.entries(dati)) fixture.componentRef.setInput(k, v);
      fixture.detectChanges();
      return fixture;
    }

    beforeEach(() => vi.clearAllMocks());

    it('con dipendenteId crea con le API admin indicando la persona', async () => {
      const f = await monta({ data: '2030-01-07', dipendenteId: 9 });
      await f.componentInstance.salva();
      expect(admin.crea).toHaveBeenCalledWith(expect.objectContaining({ dipendenteId: 9, dal: '2030-01-07' }));
      expect(personale.crea).not.toHaveBeenCalled();
    });

    it('senza dipendenteId resta sulle API personali', async () => {
      const f = await monta({ data: '2030-01-07' });
      await f.componentInstance.salva();
      expect(personale.crea).toHaveBeenCalled();
      expect(admin.crea).not.toHaveBeenCalled();
    });

    it('in modifica usa le API admin senza dipendenteId e mostra la persona come testo', async () => {
      const dato = { id: 5, dipendenteId: 9, dipendenteNome: 'Luca Bianchi', data: '2030-01-07', tipo: 'Permesso', giornataIntera: false, minuti: 120, note: null };
      const f = await monta({ dato, dipendenteId: 9 });
      expect((f.nativeElement as HTMLElement).querySelector('[data-testid="persona-assenza"]')?.textContent).toBe('Luca Bianchi');
      expect((f.nativeElement as HTMLElement).querySelector('[data-testid="campo-persona-assenza"]')).toBeNull();
      await f.componentInstance.salva();
      expect(admin.modifica).toHaveBeenCalledWith(5, expect.not.objectContaining({ dipendenteId: expect.anything() }));
    });

    it('con l\'elenco delle persone mostra il campo "Persona"; scegliere sé stesso torna alle API personali', async () => {
      const persone = [{ id: 1, nome: 'Anna (io)' }, { id: 2, nome: 'Luca' }];
      const f = await monta({ data: '2030-01-07', dipendenteId: 2, persone, proprioId: 1 });
      expect((f.nativeElement as HTMLElement).querySelector('[data-testid="campo-persona-assenza"]')).not.toBeNull();
      expect(f.componentInstance.selezionata()).toBe(2);
      f.componentInstance.scegli(1);
      await f.componentInstance.salva();
      expect(personale.crea).toHaveBeenCalled();
      expect(admin.crea).not.toHaveBeenCalled();
      f.componentInstance.scegli(2);
      await f.componentInstance.salva();
      expect(admin.crea).toHaveBeenCalledWith(expect.objectContaining({ dipendenteId: 2 }));
    });
  });
});
