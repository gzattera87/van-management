import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AlertController, ModalController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { LavoroDaFare, LavoroPianificato } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { ModaleLavoro } from './lavoro-pianificato.modal';

const indirizzo = (id: number, predefinito = false) =>
  ({ id, etichetta: null, indirizzoCompleto: `Via ${id}`, latitudine: null, longitudine: null, noteAccesso: null, predefinito });
const clienti = [{ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo(40), indirizzo(41, true)] }];
const crea = vi.fn();
const creazione = [
  { provide: AziendaCorrenteService, useValue: { amministratore: () => true } },
  { provide: CreazioneInLineaService, useValue: { crea } },
];
const lavoro: LavoroPianificato = {
  id: 3, data: '2026-12-17', oraInizio: '08:00:00', clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41,
  indirizzo: 'Via 41', indirizzoEtichetta: null, note: 'cancello', stato: 'Pianificato', minutiPrevisti: 180,
  attivita: [{ tipoAttivitaId: 1, nome: 'Potatura', minuti: 180, descrizione: null }],
  dipendenti: [{ dipendenteId: 10, nome: 'Luca', cognome: 'Bianchi', stato: 'DaFare', assente: false, interventoId: null }],
};

describe('ModaleLavoro', () => {
  const api = {
    crea: vi.fn(() => Promise.resolve({})), modifica: vi.fn(() => Promise.resolve({})), duplica: vi.fn(() => Promise.resolve({})),
    annulla: vi.fn(() => Promise.resolve({})), elimina: vi.fn(() => Promise.resolve()),
    voci: vi.fn(async (): Promise<unknown[]> => []),
  };
  const modal = { dismiss: vi.fn(() => Promise.resolve(true)) };
  let risposta: { role: string; data?: unknown };
  const alert = { create: vi.fn(async () => ({ present: async () => undefined, onDidDismiss: async () => risposta })) };

  async function monta(componentProps: Partial<ModaleLavoro> = { dataIniziale: '2026-12-17' }) {
    await TestBed.configureTestingModule({
      imports: [ModaleLavoro],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: ModalController, useValue: modal },
        { provide: AlertController, useValue: alert },
        ...creazione,
        {
          provide: AnagraficheService, useValue: {
            dipendenti: async () => [
              { id: 10, nome: 'Luca', cognome: 'Bianchi', attivo: true, registraOre: true },
              { id: 11, nome: 'Marco', cognome: 'Neri', attivo: true, registraOre: true },
              { id: 12, nome: 'Ufficio', cognome: 'Rossi', attivo: true, registraOre: false },
              { id: 13, nome: 'Ex', cognome: 'Gialli', attivo: false, registraOre: true },
            ],
          },
        },
        { provide: CataloghiService, useValue: { cataloghi: signal({ attivita: [{ id: 1, nome: 'Potatura' }], passoMinuti: 15 }), carica: async () => undefined } },
        { provide: ClientiService, useValue: { clienti: signal(clienti), carica: async () => undefined } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleLavoro);
    Object.assign(fixture.componentInstance, componentProps);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, m: fixture.componentInstance };
  }

  beforeEach(() => {
    vi.clearAllMocks();
    risposta = { role: 'destructive' };
  });

  it('serve data, cliente, indirizzo e almeno un dipendente', async () => {
    const { m } = await monta();
    expect(m.persone().map((p) => p.dipendenteId)).toEqual([10, 11]);
    expect(m.valido()).toBe(false);
    m.scegliCliente(clienti[0]);
    expect(m.indirizzoId()).toBe(41);
    expect(m.valido()).toBe(false);
    m.cambiaDipendente(10);
    expect(m.valido()).toBe(true);
    m.data.set('');
    expect(m.valido()).toBe(false);
  });

  it('invia ora, attività con e senza durata e note ripulite', async () => {
    const { m } = await monta();
    m.scegliCliente(clienti[0]);
    m.cambiaDipendente(10);
    m.cambiaDipendente(11);
    m.ora.set('08:00');
    m.aggiungiAttivita(1);
    m.impostaMinuti(0, 180);
    m.aggiungiAttivita(1);
    m.varia(1, -1);
    m.note.set('  ');
    await m.salva();
    expect(api.crea).toHaveBeenCalledWith({
      data: '2026-12-17', oraInizio: '08:00:00', clienteId: 12, indirizzoClienteId: 41, dipendentiIds: [10, 11],
      attivita: [{ tipoAttivitaId: 1, minuti: 180, descrizione: null }, { tipoAttivitaId: 1, minuti: null, descrizione: null }],
      note: null, lavoroDaFareId: null,
    });
    expect(modal.dismiss).toHaveBeenCalledWith('Lavoro salvato', 'salvato');
  });

  it('in modifica parte dai dati del lavoro; senza ora è a giornata intera', async () => {
    const { m } = await monta({ lavoro });
    m.ora.set('');
    await m.salva();
    expect(api.modifica).toHaveBeenCalledWith(3, expect.objectContaining({ oraInizio: null, dipendentiIds: [10], note: 'cancello' }));
  });

  it('Annulla ed Elimina chiedono conferma', async () => {
    const { m } = await monta({ lavoro });
    risposta = { role: 'cancel' };
    await m.annullaLavoro();
    await m.elimina();
    expect(api.annulla).not.toHaveBeenCalled();
    expect(api.elimina).not.toHaveBeenCalled();

    risposta = { role: 'destructive' };
    await m.annullaLavoro();
    await m.elimina();
    expect(api.annulla).toHaveBeenCalledWith(3);
    expect(api.elimina).toHaveBeenCalledWith(3);
  });

  it('Duplica nella data scelta', async () => {
    const { m } = await monta({ lavoro });
    risposta = { role: 'confirm', data: { values: { data: '2026-12-24' } } };
    await m.duplica();
    expect(api.duplica).toHaveBeenCalledWith(3, '2026-12-24');
  });

  it('un indirizzo non più attivo resta quello mostrato e salvato', async () => {
    const { m } = await monta({ lavoro: { ...lavoro, indirizzoClienteId: 39, indirizzo: 'Via vecchia' } });
    expect(m.cliente()!.indirizzi.map((i) => i.id)).toEqual([40, 41, 39]);
    expect(m.cliente()!.indirizzi[2].etichetta).toBe('non più attivo');
    expect(m.richiesta().indirizzoClienteId).toBe(39);
    expect(m.modificato()).toBe(false);
  });

  it('con modifiche non salvate non si duplica', async () => {
    const { fixture, m } = await monta({ lavoro });
    const duplica = () => (fixture.nativeElement as HTMLElement).querySelector('[data-testid="duplica-lavoro"]') as HTMLElement & { disabled: boolean };
    expect(duplica().disabled).toBe(false);
    m.ora.set('09:00');
    fixture.detectChanges();
    expect(m.modificato()).toBe(true);
    expect(duplica().disabled).toBe(true);
  });

  it('crea in linea cliente, indirizzo e attività, non la voce della lista lavori', async () => {
    const { fixture, m } = await monta();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[data-testid="lavoro-nuova-attivita"]')).not.toBeNull();

    crea.mockResolvedValueOnce({ id: 30, nome: 'Bar Centrale', indirizzi: [indirizzo(70, true)] });
    m.cerca.set('Bar Centrale');
    await m.nuovoCliente();
    expect(crea).toHaveBeenCalledWith('cliente', { nomeIniziale: 'Bar Centrale' });
    expect([m.clienteId(), m.indirizzoId()]).toEqual([30, 70]);

    crea.mockResolvedValueOnce({ id: 3 });
    await m.nuovaAttivita();
    expect(m.righe().map((r) => r.tipoAttivitaId)).toEqual([3]);

    await m.scegliCliente(clienti[0]);
    fixture.detectChanges();
    const opzioni = [...el.querySelectorAll('[data-testid="lavoro-indirizzo"] ion-select-option')];
    expect(opzioni.at(-1)!.textContent).toBe('+ Nuovo…');
    expect(el.querySelector('[data-testid="lavoro-voce"]')?.textContent ?? '').not.toContain('Nuovo');
  });

  it('un lavoro annullato non si salva né si riannulla', async () => {
    const { fixture } = await monta({ lavoro: { ...lavoro, stato: 'Annullato' } });
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[data-testid="salva-lavoro"]')).toBeNull();
    expect(el.querySelector('[data-testid="annulla-lavoro"]')).toBeNull();
    expect(el.querySelector('[data-testid="duplica-lavoro"]')).not.toBeNull();
  });
});

describe('ModaleLavoro: dalla lista lavori', () => {
  const voce = {
    id: 7, tipoAttivitaId: 1, descrizione: 'Rifacimento prato', note: 'chiedere le chiavi', minutiResidui: 720,
  } as LavoroDaFare;
  const api = { crea: vi.fn(() => Promise.resolve({})), modifica: vi.fn(() => Promise.resolve({})), voci: vi.fn(async () => [voce]) };

  async function monta(componentProps: Partial<ModaleLavoro> = { dataIniziale: '2026-12-17' }) {
    await TestBed.configureTestingModule({
      imports: [ModaleLavoro],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: ModalController, useValue: { dismiss: vi.fn() } },
        { provide: AlertController, useValue: {} },
        ...creazione,
        { provide: AnagraficheService, useValue: { dipendenti: async () => [] } },
        { provide: CataloghiService, useValue: { cataloghi: signal({ attivita: [{ id: 1, nome: 'Potatura' }], passoMinuti: 15 }), carica: async () => undefined } },
        { provide: ClientiService, useValue: { clienti: signal(clienti), carica: async () => undefined } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleLavoro);
    Object.assign(fixture.componentInstance, componentProps);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, m: fixture.componentInstance };
  }

  beforeEach(() => vi.clearAllMocks());

  it('offre le voci aperte del cliente, precompila attività e note vuote e le azzera cambiando cliente', async () => {
    const { m } = await monta();
    expect(api.voci).not.toHaveBeenCalled();
    await m.scegliCliente(clienti[0]);
    expect(api.voci).toHaveBeenCalledWith({ clienteId: 12 });
    expect(m.opzioniVoci()).toEqual([{ id: 7, testo: 'Rifacimento prato · restano 12 h' }]);

    m.scegliVoce(7);
    expect(m.richiesta()).toMatchObject({
      lavoroDaFareId: 7, note: 'chiedere le chiavi', attivita: [{ tipoAttivitaId: 1, minuti: null, descrizione: 'Rifacimento prato' }],
    });

    m.cambiaCliente();
    expect([m.voceId(), m.opzioniVoci()]).toEqual([null, []]);
  });

  it('non sovrascrive attività e note già scritte', async () => {
    const { m } = await monta();
    await m.scegliCliente(clienti[0]);
    m.aggiungiAttivita(1);
    m.impostaMinuti(0, 240);
    m.note.set('mie');
    m.scegliVoce(7);
    expect(m.richiesta()).toMatchObject({ note: 'mie', attivita: [{ tipoAttivitaId: 1, minuti: 240, descrizione: null }] });
  });

  it('in modifica mantiene la voce collegata anche se non è più tra le aperte', async () => {
    api.voci.mockResolvedValueOnce([]);
    const { m } = await monta({ lavoro: { ...lavoro, lavoroDaFareId: 5, lavoroDaFareDescrizione: 'Siepe' } });
    expect(m.opzioniVoci()).toEqual([{ id: 5, testo: 'Siepe' }]);
    expect(m.richiesta().lavoroDaFareId).toBe(5);
    expect(m.modificato()).toBe(false);
  });
});
