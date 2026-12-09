import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { durata, spostaGiorni } from './formati';
import { AdminInterventiService, InterventiService } from './interventi.service';
import { Intervento, InterventoInput } from './modelli';

const base = `${environment.apiBase}/api/v1/aziende/5`;
const input: InterventoInput = {
  data: '2026-12-09', clienteId: 12, indirizzoClienteId: 41, mezzoId: 2, kmManuali: null, note: null,
  attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }], attrezzature: [],
};
const salvato = (mezzoId: number | null): Intervento => ({
  id: 3, data: '2026-12-09', clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 12',
  indirizzoEtichetta: null, mezzoId, mezzoNome: null, kmManuali: null, note: null, minutiTotali: 120,
  attivita: [], attrezzature: [], avvisi: [],
});

describe('InterventiService', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('legge il giorno e il riepilogo del mese dell\'azienda corrente', async () => {
    const s = TestBed.inject(InterventiService);
    const giorno = s.elenco('2026-12-09');
    http.expectOne(`${base}/interventi?dal=2026-12-09&al=2026-12-09`).flush([]);
    expect(await giorno).toEqual([]);

    const mese = s.riepilogoMese(2026, 11);
    http.expectOne(`${base}/interventi/riepilogo-mese?anno=2026&mese=11`).flush({ giorni: [], minutiTotali: 0 });
    expect((await mese).minutiTotali).toBe(0);
  });

  it('ricorda l\'ultimo mezzo usato, anche "nessuno"', async () => {
    const s = TestBed.inject(InterventiService);
    expect(s.ultimoMezzo()).toBeUndefined();

    const c = s.crea(input);
    http.expectOne((r) => r.method === 'POST' && r.url === `${base}/interventi`).flush(salvato(2));
    await c;
    expect(s.ultimoMezzo()).toBe(2);

    const m = s.modifica(3, { ...input, mezzoId: null });
    http.expectOne((r) => r.method === 'PUT' && r.url === `${base}/interventi/3`).flush(salvato(null));
    await m;
    expect(s.ultimoMezzo()).toBeNull();
  });

  it('filtri amministrativi solo se valorizzati', async () => {
    const s = TestBed.inject(AdminInterventiService);
    const p = s.elenco({ anno: 2026, mese: 11, clienteId: 7, dipendenteId: null, anomalie: false });
    http.expectOne(`${base}/admin/interventi?anno=2026&mese=11&clienteId=7`).flush({ elementi: [] });
    await p;
  });
});

describe('formati', () => {
  it('durate come "2 h 30"', () => {
    expect(durata(150)).toBe('2 h 30');
    expect(durata(120)).toBe('2 h');
    expect(durata(45)).toBe('45 min');
    expect(durata(65)).toBe('1 h 05');
  });

  it('sposta i giorni attraverso i mesi', () => {
    expect(spostaGiorni('2026-12-01', -1)).toBe('2026-11-30');
    expect(spostaGiorni('2026-12-31', 1)).toBe('2027-01-01');
  });
});
