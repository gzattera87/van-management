import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { AlertController, ModalController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import type { Attrezzatura, Dipendente, UnitaMisura } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';

import { ModaleAttrezzatura, ModaleDipendente } from './modali';
import { ModaleCanone, ModaleCliente } from './modali-clienti';

const crea = vi.fn();
const creazione = [
  { provide: AziendaCorrenteService, useValue: { amministratore: () => true } },
  { provide: CreazioneInLineaService, useValue: { crea } },
];

/** Sceglie «+ Nuovo…» in un ion-select, come farebbe il componente. */
async function scegliNuovo(fixture: ComponentFixture<unknown>, testid: string, value: unknown) {
  const select = (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${testid}"]`) as HTMLElement & { value: unknown };
  select.value = value;
  select.dispatchEvent(new CustomEvent('ionChange', { detail: { value } }));
  await fixture.whenStable();
  fixture.detectChanges();
  return select;
}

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
        ...creazione,
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleAttrezzatura);
    const m = fixture.componentInstance;
    Object.assign(m, { dato, elencoUnita: elenco });
    fixture.detectChanges();
    return m;
  }

  beforeEach(() => vi.clearAllMocks());

  it('l\'unità creata da «+ Nuovo…» entra nell\'elenco ed è selezionata', async () => {
    await TestBed.configureTestingModule({
      imports: [ModaleAttrezzatura],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: api },
        { provide: ModalController, useValue: modal },
        ...creazione,
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleAttrezzatura);
    const m = fixture.componentInstance;
    Object.assign(m, { elencoUnita: elenco, tipoCosto: 'Unitario' });
    fixture.detectChanges();
    crea.mockResolvedValueOnce(unita(4, 'm³'));

    await scegliNuovo(fixture, 'campo-unita', NUOVO);

    expect(crea).toHaveBeenCalledWith('unita-misura', {});
    expect(m.unitaMisuraId).toBe(4);
    expect(m.scelte().map((u) => u.sigla)).toEqual(['pz', 'm³']);
  });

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

describe('ModaleCliente: nome proposto', () => {
  it('il nuovo cliente parte dal testo cercato', async () => {
    await TestBed.configureTestingModule({
      imports: [ModaleCliente],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: {} },
        { provide: ModalController, useValue: {} },
        { provide: AlertController, useValue: {} },
        ...creazione,
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleCliente);
    Object.assign(fixture.componentInstance, { nomeIniziale: 'Bar Centrale' });
    fixture.detectChanges();
    expect(fixture.componentInstance.nome).toBe('Bar Centrale');
  });
});

describe('ModaleCanone: attività comprese', () => {
  it('la nuova attività si aggiunge alla selezione esistente', async () => {
    const tipo = (id: number, nome: string) => ({ id, nome, ordine: id, tariffaOraria: null, attivo: true });
    await TestBed.configureTestingModule({
      imports: [ModaleCanone],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: { tipiAttivita: async () => [tipo(1, 'Tosatura')] } },
        { provide: ModalController, useValue: {} },
        ...creazione,
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleCanone);
    const m = fixture.componentInstance;
    m.attivitaIds = [1];
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    crea.mockResolvedValueOnce(tipo(2, 'Potatura siepi'));

    const select = await scegliNuovo(fixture, 'campo-attivita-comprese', [1, NUOVO]);

    expect(m.attivitaIds).toEqual([1, 2]);
    expect(select.value).toEqual([1, 2]);
    expect(select.textContent).toContain('Potatura siepi');
  });
});
