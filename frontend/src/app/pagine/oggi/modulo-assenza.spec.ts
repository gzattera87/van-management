import { TestBed } from '@angular/core/testing';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AssenzeService } from '../../core/assenze.service';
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
});
