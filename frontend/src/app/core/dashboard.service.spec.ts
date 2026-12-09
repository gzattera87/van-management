import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import {
  AndamentoMese, calcolaKpi, DashboardDipendente, DashboardService, intervalloPreimpostato, ordina, spostaMese,
  testoCoperturaMargine,
} from './dashboard.service';

const base = `${environment.apiBase}/api/v1/aziende/5/admin/dashboard`;

const mese = (m: string, imponibile: number, minuti: number, provvisorio = false): AndamentoMese =>
  ({ mese: m, imponibile, minuti, provvisorio, imponibileAnnoPrima: 0 });
const dip = (id: number, minuti: number, margine: number | null): DashboardDipendente =>
  ({ dipendenteId: id, nome: `D${id}`, minuti, importoManodopera: 0, costoInterno: margine === null ? null : 0, margine });

describe('DashboardService', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('legge i sei indicatori dell\'azienda corrente con lo stesso intervallo', async () => {
    const p = TestBed.inject(DashboardService).leggi({ dal: '2026-01', al: '2026-12' });
    const voci = ['andamento', 'clienti', 'attivita', 'dipendenti', 'trasferte', 'attrezzature'];
    for (const v of voci) {
      const r = http.expectOne((x) => x.url === `${base}/${v}`);
      expect(r.request.params.get('dal')).toBe('2026-01');
      expect(r.request.params.get('al')).toBe('2026-12');
      r.flush(v === 'trasferte' ? { km: 0, importo: 0, incidenzaPercentuale: 0 } : []);
    }
    const d = await p;
    expect(d.trasferte.km).toBe(0);
    expect(d.clienti).toEqual([]);
  });
});

describe('funzioni della dashboard', () => {
  it('intervalli preimpostati', () => {
    const oggi = new Date(2026, 1, 10); // febbraio 2026
    expect(intervalloPreimpostato('12mesi', oggi)).toEqual({ dal: '2025-03', al: '2026-02' });
    expect(intervalloPreimpostato('anno', oggi)).toEqual({ dal: '2026-01', al: '2026-02' });
    expect(intervalloPreimpostato('annoScorso', oggi)).toEqual({ dal: '2025-01', al: '2025-12' });
    expect(spostaMese('2026-01', -1)).toBe('2025-12');
  });

  it('KPI: totali, €/ora medio e margine sulle sole ore coperte', () => {
    const k = calcolaKpi([mese('2026-10', 800, 1200), mese('2026-11', 400, 1200, true)],
      [dip(1, 1872, 150.5), dip(2, 528, null)]);
    expect(k.imponibile).toBe(1200);
    expect(k.minuti).toBe(2400);
    expect(k.euroOra).toBe(30);
    expect(k.margine).toBe(150.5);
    expect(k.coperturaMargine).toBe(78);
    expect(k.provvisorio).toBe(true);
    expect(testoCoperturaMargine(k)).toBe('Margine calcolato sul 78% delle ore');
  });

  it('copertura completa o assente', () => {
    expect(testoCoperturaMargine(calcolaKpi([], [dip(1, 60, 10)]))).toBeNull();
    const nessuno = calcolaKpi([], [dip(1, 60, null)]);
    expect(nessuno.margine).toBeNull();
    expect(testoCoperturaMargine(nessuno)).toContain('non calcolabile');
    const vuoto = calcolaKpi([], []);
    expect(vuoto.euroOra).toBeNull();
    expect(testoCoperturaMargine(vuoto)).toBeNull();
  });

  it('ordina numeri e testi, con i null in fondo', () => {
    const righe = [{ n: 'Bruno', v: 2 as number | null }, { n: 'anna', v: null }, { n: 'Carla', v: 5 }];
    expect(ordina(righe, 'v', 'desc').map((r) => r.n)).toEqual(['Carla', 'Bruno', 'anna']);
    expect(ordina(righe, 'v', 'asc').map((r) => r.n)).toEqual(['Bruno', 'Carla', 'anna']);
    expect(ordina(righe, 'n', 'asc').map((r) => r.n)).toEqual(['anna', 'Bruno', 'Carla']);
    expect(righe[0].n).toBe('Bruno');
  });
});
