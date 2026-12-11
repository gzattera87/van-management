import { TestBed } from '@angular/core/testing';
import { ModalController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import type { Attrezzatura, Dipendente, UnitaMisura } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';

import { ModaleAttrezzatura, ModaleDipendente } from './modali';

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

describe('ModaleDipendente: ore di lavoro al giorno', () => {
  const api = { salvaDipendente: vi.fn(() => Promise.resolve({})) };
  const modal = { dismiss: vi.fn(() => Promise.resolve(true)) };

  const luca: Dipendente = {
    id: 4,
    nome: 'Luca',
    cognome: 'Bianchi',
    email: 'luca@test.it',
    ruolo: 'Operatore',
    registraOre: true,
    costoOrario: 32,
    costoInternoOrario: null,
    oreGiornata: 6,
    attivo: true,
    collegato: true,
  };

  async function monta(dato?: Dipendente) {
    await TestBed.configureTestingModule({
      imports: [ModaleDipendente],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: api },
        { provide: PianificazioneService, useValue: {} },
        { provide: ModalController, useValue: modal },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleDipendente);
    Object.assign(fixture.componentInstance, { dato });
    fixture.detectChanges();
    await fixture.whenStable();
    return fixture;
  }

  const campo = (f: { nativeElement: HTMLElement }) =>
    f.nativeElement.querySelector('[data-testid="campo-ore-giornata"]');

  beforeEach(() => vi.clearAllMocks());

  it('propone 8 ore e le invia nella richiesta', async () => {
    const f = await monta();
    const m = f.componentInstance;
    expect(m.oreGiornata).toBe(8);
    expect(campo(f)).not.toBeNull();
    Object.assign(m, { nome: 'Ahmed', cognome: 'Rossi', email: 'ahmed@test.it', costoOrario: 30, oreGiornata: '4' });
    await m.salva();
    expect(api.salvaDipendente).toHaveBeenCalledWith(expect.objectContaining({ oreGiornata: 4 }), undefined);
  });

  it('non è valida con 0 o 25 ore', async () => {
    const m = (await monta(luca)).componentInstance;
    expect(m.oreGiornata).toBe(6);
    expect(m.valido()).toBe(true);
    m.oreGiornata = 0;
    expect(m.valido()).toBe(false);
    m.oreGiornata = 25;
    expect(m.valido()).toBe(false);
  });

  it('nasconde il campo senza RegistraOre e mantiene il valore salvato', async () => {
    const f = await monta(luca);
    const m = f.componentInstance;
    m.registraOre = false;
    m.oreGiornata = 0;
    f.detectChanges();
    expect(campo(f)).toBeNull();
    expect(m.valido()).toBe(true);
    await m.salva();
    expect(api.salvaDipendente).toHaveBeenCalledWith(expect.objectContaining({ oreGiornata: 6 }), 4);
  });
});
