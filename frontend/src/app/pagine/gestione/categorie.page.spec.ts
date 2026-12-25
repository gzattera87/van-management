import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { ArticoliService } from '../../core/articoli.service';
import type { CategoriaArticolo } from '../../core/modelli';

import { CategoriePage } from './categorie.page';

const categoria = (x: Partial<CategoriaArticolo> = {}): CategoriaArticolo => ({
  id: 3,
  nome: 'Batterie',
  categoriaPadreId: null,
  ordine: 0,
  attivo: true,
  prefisso: 'BATT',
  prefissoModificabile: true,
  ...x,
});

describe('CategoriePage', () => {
  let fixture: ComponentFixture<CategoriePage>;
  let pagina: CategoriePage;
  const api = { categorie: vi.fn(), salvaCategoria: vi.fn(), eliminaCategoria: vi.fn() };

  async function monta(...categorie: CategoriaArticolo[]) {
    api.categorie.mockResolvedValue(categorie);
    await TestBed.configureTestingModule({
      imports: [CategoriePage],
      providers: [provideRouter([]), provideIonicAngular(), { provide: ArticoliService, useValue: api }],
    }).compileComponents();
    fixture = TestBed.createComponent(CategoriePage);
    pagina = fixture.componentInstance;
    await pagina.ionViewWillEnter();
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const trova = (id: string) => el().querySelector(`[data-testid="${id}"]`);

  beforeEach(() => vi.clearAllMocks());

  it("mostra il prefisso nell'elenco e lo rimanda riattivando", async () => {
    await monta(categoria({ attivo: false }));
    expect(trova('prefisso')?.textContent?.trim()).toBe('BATT');
    await pagina.riattiva(categoria({ attivo: false }));
    expect(api.salvaCategoria).toHaveBeenCalledWith(
      { nome: 'Batterie', prefisso: 'BATT', categoriaPadreId: null, ordine: 0, attivo: true },
      3,
    );
  });

  it('scrive il prefisso in maiuscolo e lo invia', async () => {
    await monta();
    const campo = trova('campo-prefisso') as HTMLElement & { value?: string };
    campo.value = 'batt';
    campo.dispatchEvent(new CustomEvent('ionInput'));
    expect(campo.value).toBe('BATT');
    pagina.form.nome = 'Batterie';
    await pagina.salva();
    expect(api.salvaCategoria).toHaveBeenCalledWith(
      expect.objectContaining({ nome: 'Batterie', prefisso: 'BATT' }),
      undefined,
    );
  });

  it('rende il prefisso di sola lettura, spiegando perché, quando è già in un codice', async () => {
    await monta(categoria({ prefissoModificabile: false }));
    expect(trova('prefisso-bloccato')).toBeNull();
    pagina.modifica(categoria({ prefissoModificabile: false }));
    fixture.detectChanges();
    expect((trova('campo-prefisso') as HTMLElement & { readonly?: boolean }).readonly).toBe(true);
    expect(trova('prefisso-bloccato')?.textContent).toContain('non si può più cambiare');
    expect(pagina.form.prefisso).toBe('BATT');
  });
});
