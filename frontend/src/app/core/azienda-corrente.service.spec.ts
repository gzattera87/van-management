import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { Me } from './modelli';
import { SessioneService } from './sessione.service';

const me: Me = {
  id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
  aziende: [
    { id: 5, ragioneSociale: 'A', dipendenteId: 1, ruolo: 'Operatore', registraOre: true, logoVersione: null },
    { id: 7, ragioneSociale: 'B', dipendenteId: 2, ruolo: 'Amministratore', registraOre: true, logoVersione: null },
  ],
};

describe('AziendaCorrenteService', () => {
  beforeEach(() => localStorage.clear());

  it('parte dalla prima azienda e ricorda la scelta', async () => {
    const s = TestBed.inject(AziendaCorrenteService);
    TestBed.inject(SessioneService).me.set(me);
    await s.inizializza(me);
    expect(s.aziendaId()).toBe(5);

    await s.imposta(7);
    const dopo = TestBed.inject(AziendaCorrenteService);
    await dopo.inizializza(me);
    expect(dopo.aziendaId()).toBe(7);
  });

  it('ignora un\'azienda salvata che non è più disponibile', async () => {
    const s = TestBed.inject(AziendaCorrenteService);
    await s.imposta(99);
    TestBed.inject(SessioneService).me.set(me);
    await s.inizializza(me);
    expect(s.aziendaId()).toBe(5);
  });

  it('costruisce gli URL dall\'azienda corrente', async () => {
    const s = TestBed.inject(AziendaCorrenteService);
    await s.imposta(7);
    expect(s.url('interventi')).toBe(`${environment.apiBase}/api/v1/aziende/7/interventi`);
    expect(s.url('admin/clienti')).toBe(`${environment.apiBase}/api/v1/aziende/7/admin/clienti`);
  });
});
