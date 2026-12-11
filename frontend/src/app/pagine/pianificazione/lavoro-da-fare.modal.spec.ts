import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AlertController, ModalController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { LavoroDaFare } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { ModaleLavoroDaFare } from './lavoro-da-fare.modal';

const indirizzo = (id: number, predefinito = false) =>
  ({ id, etichetta: null, indirizzoCompleto: `Via ${id}`, latitudine: null, longitudine: null, noteAccesso: null, predefinito });
const clienti = [{ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo(40), indirizzo(41, true)] }];
const voce = {
  id: 7, tipoAttivitaId: 1, tipoAttivitaNome: 'Potatura', descrizione: 'Prato', clienteId: 12, clienteNome: 'Giulia Verdi',
  indirizzoClienteId: 41, indirizzo: 'Via 41', indirizzoEtichetta: null, dipendentePreferitoId: 10, dipendentePreferitoNome: 'Luca Bianchi',
  stimaMinuti: 1200, nonPrimaDel: '2026-12-14', entroIl: null, note: null, stato: 'InParte',
} as LavoroDaFare;

describe('ModaleLavoroDaFare', () => {
  const api = {
    creaVoce: vi.fn(() => Promise.resolve({})), modificaVoce: vi.fn(() => Promise.resolve({})),
    chiudiVoce: vi.fn(() => Promise.resolve({})), riapriVoce: vi.fn(() => Promise.resolve({})),
    eliminaVoce: vi.fn(() => Promise.resolve()),
  };
  const modal = { dismiss: vi.fn(() => Promise.resolve(true)) };
  const crea = vi.fn();
  const alert = { create: vi.fn(async () => ({ present: async () => undefined, onDidDismiss: async () => ({ role: 'destructive' }) })) };

  async function monta(componentProps: Partial<ModaleLavoroDaFare> = {}) {
    await TestBed.configureTestingModule({
      imports: [ModaleLavoroDaFare],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: ModalController, useValue: modal },
        { provide: AlertController, useValue: alert },
        { provide: AziendaCorrenteService, useValue: { amministratore: () => true } },
        { provide: CreazioneInLineaService, useValue: { crea } },
        {
          provide: AnagraficheService, useValue: {
            dipendenti: async () => [
              { id: 10, nome: 'Luca', cognome: 'Bianchi', attivo: true, registraOre: true },
              { id: 12, nome: 'Ufficio', cognome: 'Rossi', attivo: true, registraOre: false },
              { id: 13, nome: 'Ex', cognome: 'Gialli', attivo: false, registraOre: true },
            ],
          },
        },
        { provide: CataloghiService, useValue: { cataloghi: signal({ attivita: [{ id: 1, nome: 'Potatura' }], passoMinuti: 15 }), carica: async () => undefined } },
        { provide: ClientiService, useValue: { clienti: signal(clienti), carica: async () => undefined } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ModaleLavoroDaFare);
    Object.assign(fixture.componentInstance, componentProps);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, m: fixture.componentInstance };
  }

  beforeEach(() => vi.clearAllMocks());

  it('controlla campi obbligatori, passo della stima e date prima di inviare', async () => {
    const { m } = await monta();
    expect(m.persone().map((p) => p.dipendenteId)).toEqual([10]);
    expect(m.valido()).toBe(false);
    m.descrizione.set('Prato');
    m.tipoAttivitaId.set(1);
    m.scegliCliente(clienti[0]);
    expect(m.valido()).toBe(false);
    m.ore.set('20');
    expect(m.valido()).toBe(true);

    m.ore.set('0');
    expect([m.valido(), m.erroreOre()]).toEqual([false, 'La stima deve essere maggiore di zero']);
    m.ore.set('1.1');
    expect([m.valido(), m.erroreOre()]).toEqual([false, 'La stima va a passi di 0,25 ore']);
    m.ore.set('1,5');
    expect(m.valido()).toBe(true);

    m.nonPrimaDel.set('2026-12-20');
    m.entroIl.set('2026-12-19');
    expect([m.valido(), m.dateInvertite()]).toEqual([false, true]);
  });

  it('invia la stima in minuti', async () => {
    const { m } = await monta();
    m.descrizione.set('  Prato ');
    m.tipoAttivitaId.set(1);
    m.scegliCliente(clienti[0]);
    m.ore.set('2.25');
    m.entroIl.set('2026-12-23');
    await m.salva();
    expect(api.creaVoce).toHaveBeenCalledWith({
      tipoAttivitaId: 1, descrizione: 'Prato', clienteId: 12, indirizzoClienteId: 41, dipendentePreferitoId: null, stimaMinuti: 135,
      nonPrimaDel: null, entroIl: '2026-12-23', note: null,
    });
    expect(modal.dismiss).toHaveBeenCalledWith('Lavoro salvato', 'salvato');
  });

  it('in modifica parte dalla voce; Chiudi e Riapri secondo lo stato', async () => {
    const { fixture, m } = await monta({ voce });
    expect(m.richiesta()).toMatchObject({ stimaMinuti: 1200, dipendentePreferitoId: 10, nonPrimaDel: '2026-12-14' });
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[data-testid="riapri-voce"]')).toBeNull();
    await m.chiudiVoce();
    expect(api.chiudiVoce).toHaveBeenCalledWith(7);
  });

  it('Chiudi per una voce Parziale; Riapri per una chiusa dalle ore registrate con il testo che dice che resta aperta', async () => {
    const parziale = { ...voce, stato: 'Parziale', minutiRegistrati: 360, chiusuraAutomatica: false, riaperta: false } as LavoroDaFare;
    const a = await monta({ voce: parziale });
    const elA = a.fixture.nativeElement as HTMLElement;
    expect(elA.querySelector('[data-testid="chiudi-voce"]')).not.toBeNull();
    expect(elA.querySelector('[data-testid="riapri-voce"]')).toBeNull();
    await a.m.chiudiVoce();
    expect(api.chiudiVoce).toHaveBeenCalledWith(7);
    TestBed.resetTestingModule();

    const dalleOre = { ...voce, stato: 'Chiuso', minutiRegistrati: 360, chiusuraAutomatica: true, riaperta: false } as LavoroDaFare;
    const b = await monta({ voce: dalleOre });
    const elB = b.fixture.nativeElement as HTMLElement;
    expect(elB.querySelector('[data-testid="chiudi-voce"]')).toBeNull();
    expect(elB.querySelector('[data-testid="riapri-voce"]')).not.toBeNull();
    expect(elB.querySelector('[data-testid="riapri-nota"]')!.textContent).toContain('Resterà aperta finché non la chiudi tu');
    await b.m.riapri();
    expect(api.riapriVoce).toHaveBeenCalledWith(7);
    TestBed.resetTestingModule();

    // Chiusa a mano: nessuna nota sulla riapertura.
    const amano = { ...voce, stato: 'Chiuso', minutiRegistrati: 0, chiusuraAutomatica: false, riaperta: false } as LavoroDaFare;
    const c = await monta({ voce: amano });
    expect((c.fixture.nativeElement as HTMLElement).querySelector('[data-testid="riapri-nota"]')).toBeNull();
  });

  it('se la voce è usata mostra il messaggio del 409 e resta aperta', async () => {
    const titolo = 'La voce ha lavori pianificati collegati: chiudila invece di eliminarla';
    api.eliminaVoce.mockRejectedValueOnce(new HttpErrorResponse({ status: 409, error: { title: titolo } }));
    const { fixture, m } = await monta({ voce });
    await m.elimina();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="errore"]')!.textContent).toBe(titolo);
    expect(modal.dismiss).not.toHaveBeenCalled();
  });


  it('crea in linea cliente, indirizzo e attività, non il preferito', async () => {
    const { fixture, m } = await monta();
    const el = fixture.nativeElement as HTMLElement;
    const conNuovo = (testid: string) => [...el.querySelectorAll(`[data-testid="${testid}"] ion-select-option`)]
      .some((o) => o.textContent === '+ Nuovo…');
    expect(conNuovo('voce-attivita')).toBe(true);
    expect(conNuovo('voce-preferito')).toBe(false);

    crea.mockResolvedValueOnce({ id: 30, nome: 'Bar Centrale', indirizzi: [indirizzo(70, true)] });
    m.cerca.set('Bar Centrale');
    await m.nuovoCliente();
    expect(crea).toHaveBeenCalledWith('cliente', { nomeIniziale: 'Bar Centrale' });
    expect([m.clienteId(), m.indirizzoId()]).toEqual([30, 70]);

    m.scegliCliente(clienti[0]);
    fixture.detectChanges();
    expect(conNuovo('voce-indirizzo')).toBe(true);
  });
});
