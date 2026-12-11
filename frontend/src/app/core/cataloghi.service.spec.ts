import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { CataloghiService } from './cataloghi.service';
import { DbLocaleService } from './db-locale.service';
import { Cataloghi } from './modelli';

const url = `${environment.apiBase}/api/v1/aziende/5/cataloghi`;
const dati: Cataloghi = {
  attivita: [{ id: 1, nome: 'Tosatura prato' }],
  attrezzature: [{ id: 2, nome: 'Terriccio', tipoCosto: 'Unitario', unitaMisura: 'sacco' }],
  mezzi: [],
  passoMinuti: 15,
};

describe('CataloghiService', () => {
  let http: HttpTestingController;
  let s: CataloghiService;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(CataloghiService);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  /** Attende che la richiesta parta (il servizio legge la copia in IndexedDB prima di chiamare). */
  function attendi() {
    return vi.waitFor(() => http.expectOne(url));
  }

  it('memorizza la risposta e la rivalida con l\'ETag (304 → copia locale)', async () => {
    const primo = s.carica();
    const r1 = await attendi();
    expect(r1.request.headers.has('If-None-Match')).toBe(false);
    r1.flush(dati, { headers: { ETag: '"v1"' } });
    expect(await primo).toEqual(dati);
    expect(s.cataloghi()).toEqual(dati);

    const secondo = s.carica();
    const r2 = await attendi();
    expect(r2.request.headers.get('If-None-Match')).toBe('"v1"');
    r2.flush(null, { status: 304, statusText: 'Not Modified' });
    expect(await secondo).toEqual(dati);
  });

  it('sopravvive al ricaricamento dell\'app grazie a IndexedDB e funziona senza rete', async () => {
    const p = s.carica();
    (await attendi()).flush(dati, { headers: { ETag: '"v1"' } });
    await p;

    // Nuova istanza (app riaperta) e rete assente.
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
    const nuovo = TestBed.inject(CataloghiService);
    const offline = nuovo.carica();
    const r = await attendi();
    expect(nuovo.cataloghi()).toEqual(dati); // disponibile prima della risposta
    r.error(new ProgressEvent('error'), { status: 0 });
    expect(await offline).toEqual(dati);
  });

  it('aggiorna quando i dati cambiano e svuota all\'uscita', async () => {
    const p = s.carica();
    (await attendi()).flush(dati, { headers: { ETag: '"v1"' } });
    await p;

    const nuovi = { ...dati, passoMinuti: 30 };
    const q = s.carica();
    (await attendi()).flush(nuovi, { headers: { ETag: '"v2"' } });
    expect((await q).passoMinuti).toBe(30);

    s.svuota();
    expect(s.cataloghi()).toBeNull();
    await TestBed.inject(DbLocaleService).eliminaTutto([5]);
    expect(await (await TestBed.inject(DbLocaleService).db(5)).get('cataloghi', 'ultimo')).toBeUndefined();
  });


  it('le voci create in linea finiscono in coda senza prezzi e l\'ETag si azzera', async () => {
    const p = s.carica();
    (await attendi()).flush(dati, { headers: { ETag: '"v1"' } });
    await p;

    await s.aggiungiAttivita({ id: 3, nome: 'Potatura siepi', ordine: 9, tariffaOraria: 40, attivo: true });
    await s.aggiungiAttrezzatura({
      id: 4, nome: 'Concime', tipoCosto: 'Unitario', costo: 12, unitaMisuraId: 1, unitaMisura: 'pz', ordine: 9, attivo: true,
    });
    await s.aggiungiMezzo({ id: 5, nome: 'Furgone 3', targa: 'AB123CD', costoKm: 0.5, attivo: true });

    const attesi: Cataloghi = {
      ...dati,
      attivita: [...dati.attivita, { id: 3, nome: 'Potatura siepi' }],
      attrezzature: [...dati.attrezzature, { id: 4, nome: 'Concime', tipoCosto: 'Unitario', unitaMisura: 'pz' }],
      mezzi: [{ id: 5, nome: 'Furgone 3', targa: 'AB123CD' }],
    };
    expect(s.cataloghi()).toStrictEqual(attesi);
    const salvato = await (await TestBed.inject(DbLocaleService).db(5)).get('cataloghi', 'ultimo');
    expect(salvato).toMatchObject({ etag: null, dati: attesi });

    const q = s.carica();
    const r = await attendi();
    expect(r.request.headers.has('If-None-Match')).toBe(false);
    r.flush(attesi, { headers: { ETag: '"v2"' } });
    await q;
  });
});
