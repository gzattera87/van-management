import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { ArticoliService } from '../../core/articoli.service';
import type { Articolo, CategoriaArticolo } from '../../core/modelli';

import { ArticoloPage } from './articolo.page';

const articolo = (x: Partial<Articolo> = {}): Articolo => ({
  id: 7,
  codice: 'BATT0000000001',
  descrizione: 'Batteria',
  descrizioneEstesa: null,
  tipo: 'Materiale',
  categoriaId: 3,
  categoria: 'Batterie',
  unitaMisuraId: 1,
  unita: 'pz',
  prezzoListino: 10,
  costo: 5,
  margine: 50,
  aliquotaIvaId: 2,
  pesoKg: null,
  codiceBarre: null,
  gestitoAMagazzino: false,
  scortaMinima: null,
  attivo: true,
  ...x,
});

const batterie: CategoriaArticolo = {
  id: 3,
  nome: 'Batterie',
  categoriaPadreId: null,
  ordine: 0,
  attivo: true,
  prefisso: 'BATT',
  prefissoModificabile: false,
};

describe('ArticoloPage', () => {
  let fixture: ComponentFixture<ArticoloPage>;
  let pagina: ArticoloPage;
  const api = {
    articolo: vi.fn(),
    salvaArticolo: vi.fn(),
    simili: vi.fn(),
    categorie: vi.fn().mockResolvedValue([batterie]),
    tutteLeUnita: vi.fn().mockResolvedValue([{ id: 1, sigla: 'pz', attivo: true }]),
    tutteLeAliquote: vi.fn().mockResolvedValue([{ id: 2, descrizione: 'IVA 22%', attivo: true, predefinita: true }]),
  };

  async function monta(esistente?: Articolo) {
    if (esistente) api.articolo.mockResolvedValue(esistente);
    await TestBed.configureTestingModule({
      imports: [ArticoloPage],
      providers: [provideRouter([]), provideIonicAngular(), { provide: ArticoliService, useValue: api }],
    })
      // Le sezioni di un articolo salvato (fornitori, distinta, usato in) hanno i loro test.
      .overrideComponent(ArticoloPage, { set: { template: '' } })
      .compileComponents();
    fixture = TestBed.createComponent(ArticoloPage);
    pagina = fixture.componentInstance;
    if (esistente) fixture.componentRef.setInput('id', String(esistente.id));
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await pagina.ngOnInit();
  }

  beforeEach(() => {
    api.articolo.mockReset();
    api.salvaArticolo.mockReset();
  });

  it('crea senza inviare un codice e senza chiedere conferme per i simili', async () => {
    await monta();
    api.salvaArticolo.mockResolvedValue(articolo());
    const f = pagina.form()!;
    expect(f).not.toHaveProperty('codice');
    await pagina.salva({ ...f, descrizione: 'Batteria', categoriaId: 3, prezzoListino: 10 });
    expect(api.salvaArticolo).toHaveBeenCalledTimes(1);
    expect(api.salvaArticolo.mock.calls[0][0]).not.toHaveProperty('codice');
    expect(pagina.articolo()?.codice).toBe('BATT0000000001');
  });

  it('in modifica salva senza codice', async () => {
    await monta(articolo());
    api.salvaArticolo.mockResolvedValue(articolo({ descrizione: 'Nuova' }));
    await pagina.salva({ ...pagina.form()!, descrizione: 'Nuova' });
    expect(api.salvaArticolo.mock.calls[0][0]).not.toHaveProperty('codice');
    expect(api.salvaArticolo.mock.calls[0][1]).toBe(7);
  });

  it.each([
    ['il costo', () => pagina.aggiornaCosto(8), { costo: 8 }],
    ['il prezzo', () => pagina.aggiornaListino(20), { prezzoListino: 20 }],
  ])('aggiorna %s senza codice né campi calcolati', async (_nome, aggiorna, atteso) => {
    await monta(articolo());
    api.salvaArticolo.mockResolvedValue(articolo(atteso));
    await aggiorna();
    const [inviato] = api.salvaArticolo.mock.calls[0];
    expect(inviato).toMatchObject({ ...atteso, categoriaId: 3 });
    for (const campo of ['id', 'codice', 'categoria', 'unita', 'margine']) expect(inviato).not.toHaveProperty(campo);
  });
});

describe('ArticoloPage: il modulo', () => {
  const api = {
    articolo: vi.fn().mockResolvedValue(articolo({ tipo: 'Servizio' })),
    simili: vi.fn(),
    categorie: vi.fn().mockResolvedValue([batterie]),
    tutteLeUnita: vi.fn().mockResolvedValue([]),
    tutteLeAliquote: vi.fn().mockResolvedValue([]),
  };

  it('in creazione non ha il campo Codice ma la nota, e cerca i simili', async () => {
    await TestBed.configureTestingModule({
      imports: [ArticoloPage],
      providers: [provideRouter([]), provideIonicAngular(), { provide: ArticoliService, useValue: api }],
    }).compileComponents();
    const fixture = TestBed.createComponent(ArticoloPage);
    await fixture.componentInstance.ngOnInit();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[data-testid="campo-codice"]')).toBeNull();
    expect(el.querySelector('[data-testid="nota-codice"]')?.textContent).toContain('assegnato al salvataggio');
    expect(el.querySelector('app-articoli-simili')).not.toBeNull();
    expect(el.querySelector('[data-testid="campo-categoria"]')?.textContent).not.toContain('Nessuna');
  });
});
