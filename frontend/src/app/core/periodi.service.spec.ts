import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { meseDiLavoro } from './formati';
import { nomeDaContentDisposition, PeriodiService, StatoMeseService } from './periodi.service';

const base = `${environment.apiBase}/api/v1/aziende/5`;

describe('PeriodiService', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('usa le rotte amministrative del mese dell\'azienda corrente', async () => {
    const s = TestBed.inject(PeriodiService);

    const chiudi = s.chiudi(2026, 11, true);
    const r = http.expectOne(`${base}/admin/periodi/2026/11/chiudi`);
    expect(r.request.method).toBe('POST');
    expect(r.request.body).toEqual({ confermaAnomalie: true });
    r.flush({ anno: 2026, mese: 11, stato: 'Chiuso', modificabile: false });
    expect((await chiudi).stato).toBe('Chiuso');

    const riapri = s.riapri(2026, 11, 'Ore di Marco mancanti');
    http.expectOne(`${base}/admin/periodi/2026/11/riapri`).flush({});
    await riapri;

    const sim = s.ricalcola(2026, 11, true);
    http.expectOne(`${base}/admin/periodi/2026/11/ricalcola?simula=true`).flush({ totaleAttuale: 1, totaleNuovo: 2, variazioni: [] });
    expect((await sim).totaleNuovo).toBe(2);

    const applica = s.ricalcola(2026, 11, false);
    http.expectOne(`${base}/admin/periodi/2026/11/ricalcola`).flush({ totaleAttuale: 2, totaleNuovo: 2, variazioni: [] });
    await applica;
  });

  it('codifica la chiave dell\'anomalia da ignorare', async () => {
    const p = TestBed.inject(PeriodiService).ignora(2026, 11, 'GiornoSenzaOre:7:2026-11-12');
    http.expectOne(`${base}/admin/periodi/2026/11/anomalie/GiornoSenzaOre%3A7%3A2026-11-12/ignora`).flush(null);
    await p;
  });

  it('scarica il PDF con il nome indicato dal server', async () => {
    const p = TestBed.inject(PeriodiService).pdf(2026, 11, 12, 'sintetico', false);
    const r = http.expectOne((x) => x.url === `${base}/admin/periodi/2026/11/clienti/12/pdf`);
    expect(r.request.params.get('formato')).toBe('sintetico');
    expect(r.request.responseType).toBe('blob');
    r.flush(new Blob(['%PDF']), {
      headers: { 'Content-Disposition': 'attachment; filename=x.pdf; filename*=UTF-8\'\'green-sheets_2026-11_Giulia-Verdi.pdf' },
    });
    expect((await p).nome).toBe('green-sheets_2026-11_Giulia-Verdi.pdf');
  });

  it('modifica il canone del mese di un cliente, o lo ripristina con importo null', async () => {
    const s = TestBed.inject(PeriodiService);

    const modifica = s.canone(2026, 11, 12, 175);
    const r = http.expectOne(`${base}/admin/periodi/2026/11/clienti/12/canone`);
    expect(r.request.method).toBe('PUT');
    expect(r.request.body).toEqual({ importo: 175 });
    r.flush({ imponibile: 239, canone: { importo: 175, modificato: true } });
    expect((await modifica).canone?.importo).toBe(175);

    const ripristina = s.canone(2026, 11, 12, null);
    const r2 = http.expectOne(`${base}/admin/periodi/2026/11/clienti/12/canone`);
    expect(r2.request.body).toEqual({ importo: null });
    r2.flush({ imponibile: 414 });
    await ripristina;
  });

  it('legge lo stato del mese per le schede Oggi e Storico', async () => {
    const p = TestBed.inject(StatoMeseService).leggi(2026, 11);
    http.expectOne(`${base}/periodi/2026/11`).flush({ anno: 2026, mese: 11, stato: 'InVerifica', modificabile: false });
    expect((await p).modificabile).toBe(false);
  });
});

describe('utilità della chiusura mensile', () => {
  it('ricava il nome del file da Content-Disposition', () => {
    expect(nomeDaContentDisposition('attachment; filename="a b.xlsx"', 'x')).toBe('a b.xlsx');
    expect(nomeDaContentDisposition('attachment; filename=a.pdf; filename*=UTF-8\'\'Caff%C3%A8.pdf', 'x')).toBe('Caffè.pdf');
    expect(nomeDaContentDisposition(null, 'predefinito.pdf')).toBe('predefinito.pdf');
  });

  it('propone il mese precedente fino al 15, poi il corrente', () => {
    expect(meseDiLavoro(new Date(2026, 11, 9))).toEqual({ anno: 2026, mese: 11 });
    expect(meseDiLavoro(new Date(2026, 11, 15))).toEqual({ anno: 2026, mese: 11 });
    expect(meseDiLavoro(new Date(2026, 11, 16))).toEqual({ anno: 2026, mese: 12 });
    expect(meseDiLavoro(new Date(2027, 0, 3))).toEqual({ anno: 2026, mese: 12 });
  });
});
