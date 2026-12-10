import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';

import { AnagrafichePage } from './anagrafiche.page';
import { ModaleUnitaMisura } from './modali';

describe('AnagrafichePage: importazione da Excel', () => {
  const api = {
    dipendenti: vi.fn(() => Promise.resolve([])),
    tipiAttivita: vi.fn(() => Promise.resolve([])),
    unitaMisura: vi.fn(() => Promise.resolve([])),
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

  it('il segmento Unità elenca le unità: le ore sono di sistema e non si aprono', async () => {
    const { fixture, pagina } = await monta();
    const apri = vi.spyOn(pagina, 'apri').mockResolvedValue(undefined);
    const pz = { id: 2, sigla: 'pz', descrizione: 'pezzo', ordine: 1, sistema: false, attivo: true };
    pagina.unita.set([{ id: 1, sigla: 'h', descrizione: 'ore', ordine: 0, sistema: true, attivo: true }, pz]);
    pagina.segmento.set('unita');
    fixture.detectChanges();

    const righe = (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('[data-testid="riga"]');
    expect(righe.length).toBe(2);
    expect(righe[0].querySelector('[data-testid="badge-sistema"]')).not.toBeNull();
    expect(righe[1].querySelector('[data-testid="badge-sistema"]')).toBeNull();
    expect(righe[1].textContent).toContain('pezzo');

    righe[0].click();
    expect(apri).not.toHaveBeenCalled();
    righe[1].click();
    expect(apri).toHaveBeenCalledWith(ModaleUnitaMisura, pz);
  });

  it('dal segmento Unità apre anagrafiche/importa/unita-misura', async () => {
    const { pagina, naviga } = await monta();
    pagina.segmento.set('unita');
    await pagina.importaDaExcel();
    expect(naviga).toHaveBeenCalledWith(['/anagrafiche/importa', 'unita-misura']);
  });

  it("al ritorno dall'importazione la lista è ricaricata", async () => {
    const { pagina } = await monta();
    pagina.ionViewWillEnter();
    await vi.waitFor(() => expect(api.mezzi).toHaveBeenCalledTimes(1));
    api.mezzi.mockResolvedValueOnce([{ id: 1, nome: 'Furgone', targa: null, costoKm: null, attivo: true }] as never);
    pagina.ionViewWillEnter();
    await vi.waitFor(() => expect(pagina.mezzi().map((m) => m.nome)).toEqual(['Furgone']));
  });
});
