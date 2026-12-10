import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';

import { AnagrafichePage } from './anagrafiche.page';

describe('AnagrafichePage: importazione da Excel', () => {
  const api = {
    dipendenti: vi.fn(() => Promise.resolve([])),
    tipiAttivita: vi.fn(() => Promise.resolve([])),
    attrezzature: vi.fn(() => Promise.resolve([])),
    mezzi: vi.fn(() => Promise.resolve([])),
    clienti: vi.fn(() => Promise.resolve([])),
  };

  async function monta() {
    await TestBed.configureTestingModule({
      imports: [AnagrafichePage],
      providers: [provideRouter([]), provideIonicAngular(), { provide: AnagraficheService, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(AnagrafichePage);
    fixture.detectChanges();
    const naviga = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    return { fixture, pagina: fixture.componentInstance, naviga };
  }

  beforeAll(() => {
    // jsdom non implementa scrollTo, che ion-segment "scrollable" usa per mostrare il segmento attivo.
    Element.prototype.scrollTo ??= () => undefined;
  });

  beforeEach(() => vi.clearAllMocks());

  it('dal segmento Mezzi apre anagrafiche/importa/mezzi', async () => {
    const { fixture, pagina, naviga } = await monta();
    pagina.segmento.set('mezzi');
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('[data-testid="importa-excel"]')!.click();
    expect(naviga).toHaveBeenCalledWith(['/anagrafiche/importa', 'mezzi']);
  });

  it('il segmento Attività corrisponde ai tipi di attività', async () => {
    const { pagina, naviga } = await monta();
    pagina.segmento.set('attivita');
    await pagina.importaDaExcel();
    expect(naviga).toHaveBeenCalledWith(['/anagrafiche/importa', 'tipi-attivita']);
  });

  it('al ritorno dall\'importazione la lista è ricaricata', async () => {
    const { pagina } = await monta();
    pagina.ionViewWillEnter();
    await vi.waitFor(() => expect(api.mezzi).toHaveBeenCalledTimes(1));
    api.mezzi.mockResolvedValueOnce([{ id: 1, nome: 'Furgone', targa: null, costoKm: null, attivo: true }] as never);
    pagina.ionViewWillEnter();
    await vi.waitFor(() => expect(pagina.mezzi().map((m) => m.nome)).toEqual(['Furgone']));
  });
});
