import { TestBed } from '@angular/core/testing';
import { ModalController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import type { Attrezzatura, UnitaMisura } from '../../core/modelli';

import { ModaleAttrezzatura } from './modali';

const unita = (id: number, sigla: string, extra: Partial<UnitaMisura> = {}): UnitaMisura => ({
  id,
  sigla,
  descrizione: null,
  ordine: id,
  sistema: false,
  attivo: true,
  ...extra,
});

const elenco = [unita(1, 'h', { sistema: true }), unita(2, 'pz'), unita(3, 'sacco', { attivo: false })];

const terriccio: Attrezzatura = {
  id: 9,
  nome: 'Terriccio',
  tipoCosto: 'Unitario',
  costo: 8,
  unitaMisuraId: 3,
  unitaMisura: 'sacco',
  ordine: 0,
  attivo: true,
};

describe('ModaleAttrezzatura: scelta dell’unità di misura', () => {
  const api = { salvaAttrezzatura: vi.fn(() => Promise.resolve({})) };
  const modal = { dismiss: vi.fn(() => Promise.resolve(true)) };

  async function monta(dato?: Attrezzatura) {
    await TestBed.configureTestingModule({
      imports: [ModaleAttrezzatura],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: api },
        { provide: ModalController, useValue: modal },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleAttrezzatura);
    const m = fixture.componentInstance;
    Object.assign(m, { dato, elencoUnita: elenco });
    fixture.detectChanges();
    return m;
  }

  beforeEach(() => vi.clearAllMocks());

  it('propone le unità attive senza le ore', async () => {
    const m = await monta();
    expect(m.scelte().map((u) => u.sigla)).toEqual(['pz']);
  });

  it("propone anche l'unità attuale se disattivata", async () => {
    const m = await monta(terriccio);
    expect(m.scelte().map((u) => u.sigla)).toEqual(['pz', 'sacco']);
    expect(m.unitaMisuraId).toBe(3);
    expect(m.unita()).toBe('sacco');
  });

  it('per il costo a unità non è valida senza unità e invia unitaMisuraId', async () => {
    const m = await monta();
    Object.assign(m, { nome: 'Concime', costo: 3, tipoCosto: 'Unitario' });
    expect(m.valido()).toBe(false);

    m.unitaMisuraId = 2;
    expect(m.valido()).toBe(true);
    await m.salva();
    expect(api.salvaAttrezzatura).toHaveBeenCalledWith(
      { nome: 'Concime', tipoCosto: 'Unitario', costo: 3, unitaMisuraId: 2, attivo: true },
      undefined,
    );
  });

  it('per il costo orario non serve e non si invia', async () => {
    const m = await monta();
    Object.assign(m, { nome: 'Tosaerba', costo: 4, unitaMisuraId: 2 });
    expect(m.valido()).toBe(true);
    await m.salva();
    expect(api.salvaAttrezzatura).toHaveBeenCalledWith(
      { nome: 'Tosaerba', tipoCosto: 'Orario', costo: 4, unitaMisuraId: null, attivo: true },
      undefined,
    );
  });
});
