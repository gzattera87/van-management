import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AdminAssenzeService, AssenzeService, descriviAssenza, messaggioAssenzeSalvate, oreDecimali, ProspettoOreService } from './assenze.service';
import { AziendaCorrenteService } from './azienda-corrente.service';

const base = `${environment.apiBase}/api/v1/aziende/5`;

describe('AssenzeService', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('usa le rotte delle proprie assenze dell\'azienda corrente', async () => {
    const s = TestBed.inject(AssenzeService);

    const elenco = s.elenco('2026-11-03');
    const g = http.expectOne((r) => r.url === `${base}/assenze`);
    expect(g.request.params.get('dal')).toBe('2026-11-03');
    expect(g.request.params.get('al')).toBe('2026-11-03');
    g.flush([]);
    expect(await elenco).toEqual([]);

    const crea = s.crea({ dal: '2026-12-22', al: '2026-12-31', tipo: 'Ferie', giornataIntera: true, minuti: null, note: null });
    const p = http.expectOne(`${base}/assenze`);
    expect(p.request.method).toBe('POST');
    expect(p.request.body.al).toBe('2026-12-31');
    p.flush([{ id: 1 }, { id: 2 }]);
    expect((await crea).length).toBe(2);

    const elimina = s.elimina(7);
    const d = http.expectOne(`${base}/assenze/7`);
    expect(d.request.method).toBe('DELETE');
    d.flush(null);
    await elimina;
  });

  it('AdminAssenzeService: elenco con dipendenteId, crea con dipendenteId, modifica ed elimina sugli id admin', async () => {
    const s = TestBed.inject(AdminAssenzeService);

    const elenco = s.elenco('2026-12-22', '2026-12-22', 9);
    const g = http.expectOne((r) => r.url === `${base}/admin/assenze`);
    expect(g.request.params.get('dipendenteId')).toBe('9');
    expect(g.request.params.get('dal')).toBe('2026-12-22');
    g.flush([]);
    expect(await elenco).toEqual([]);

    const crea = s.crea({ dipendenteId: 9, dal: '2026-12-22', al: '2026-12-31', tipo: 'Ferie', giornataIntera: true, minuti: null, note: null });
    const p = http.expectOne(`${base}/admin/assenze`);
    expect(p.request.method).toBe('POST');
    expect(p.request.body.dipendenteId).toBe(9);
    p.flush([{ id: 1 }]);
    await crea;

    const modifica = s.modifica(4, { dal: '2026-12-22', tipo: 'Permesso', giornataIntera: false, minuti: 120, note: null });
    const m = http.expectOne(`${base}/admin/assenze/4`);
    expect(m.request.method).toBe('PUT');
    expect('dipendenteId' in m.request.body).toBe(false);
    m.flush({ id: 4 });
    await modifica;

    const elimina = s.elimina(4);
    const d = http.expectOne(`${base}/admin/assenze/4`);
    expect(d.request.method).toBe('DELETE');
    d.flush(null);
    await elimina;
  });

  it('scarica il prospetto ore con il nome indicato dal server', async () => {
    const p = TestBed.inject(ProspettoOreService).excel(2026, 11);
    const r = http.expectOne((x) => x.url === `${base}/admin/prospetto-ore/excel`);
    expect(r.request.params.get('anno')).toBe('2026');
    expect(r.request.responseType).toBe('blob');
    r.flush(new Blob(['x']), { headers: { 'Content-Disposition': 'attachment; filename=Ore_2026-11.xlsx; filename*=UTF-8\'\'Ore_2026-11.xlsx' } });
    expect((await p).nome).toBe('Ore_2026-11.xlsx');
  });
});

describe('formati delle assenze', () => {
  it('descrive giornata intera e ore', () => {
    expect(descriviAssenza({ tipo: 'Maltempo', giornataIntera: true, minuti: null })).toBe('Maltempo · giornata intera');
    expect(descriviAssenza({ tipo: 'Permesso', giornataIntera: false, minuti: 150 })).toBe('Permesso · 2 h 30');
  });

  it('conferma il salvataggio di uno o più giorni', () => {
    const ferie = { id: 1, dipendenteId: 3, dipendenteNome: 'Luca Neri', data: '2026-12-22', tipo: 'Ferie' as const, giornataIntera: true, minuti: null, note: null };
    expect(messaggioAssenzeSalvate([ferie])).toBe('Ferie · giornata intera registrata');
    expect(messaggioAssenzeSalvate(ferie)).toBe('Ferie · giornata intera registrata');
    expect(messaggioAssenzeSalvate([ferie, ferie, ferie])).toBe('3 giorni di ferie registrati');
    expect(messaggioAssenzeSalvate([])).toBe('Assenza registrata');
  });

  it('mostra le ore in centesimi senza zeri', () => {
    expect(oreDecimali(0)).toBe('');
    expect(oreDecimali(90)).toBe('1,5');
    expect(oreDecimali(450)).toBe('7,5');
    expect(oreDecimali(20)).toBe('0,33');
  });
});
