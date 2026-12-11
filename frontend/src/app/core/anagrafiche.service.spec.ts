import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { environment } from '../../environments/environment';

import { AnagraficheService } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';

const base = `${environment.apiBase}/api/v1/aziende/5/admin`;

describe('AnagraficheService: unità di misura e attrezzature', () => {
  let http: HttpTestingController;
  let s: AnagraficheService;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(AnagraficheService);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  function attesa(url: string, metodo: string, corpo: unknown, risposta: object | null = {}) {
    const r = http.expectOne(`${base}/${url}`);
    expect(r.request.method).toBe(metodo);
    expect(r.request.body).toEqual(corpo);
    r.flush(risposta);
  }

  it('legge, crea e modifica le unità di misura', async () => {
    const x = { sigla: 'bancale', descrizione: null, attivo: true };

    const elenco = s.unitaMisura();
    attesa('unita-misura', 'GET', null, []);
    expect(await elenco).toEqual([]);

    const crea = s.salvaUnitaMisura(x);
    attesa('unita-misura', 'POST', x);
    await crea;

    const modifica = s.salvaUnitaMisura(x, 7);
    attesa('unita-misura/7', 'PUT', x);
    await modifica;
  });

  it('carica il logo come FormData e lo rimuove', async () => {
    const carica = s.caricaLogo(new Blob(['png'], { type: 'image/png' }));
    const r = http.expectOne(`${base}/impostazioni/logo`);
    expect(r.request.method).toBe('PUT');
    const file = (r.request.body as FormData).get('file') as File;
    expect([file.type, file.size]).toEqual(['image/png', 3]);
    r.flush({ versione: 'v1' });
    expect(await carica).toEqual({ versione: 'v1' });

    const rimuovi = s.rimuoviLogo();
    attesa('impostazioni/logo', 'DELETE', null, null);
    await rimuovi;
  });

  it('elimina e riordina le unità di misura', async () => {
    const elimina = s.elimina('unita-misura', 7);
    attesa('unita-misura/7', 'DELETE', null, { disattivato: true });
    expect(await elimina).toBe(true);

    const riordina = s.riordina('unita-misura', [3, 2]);
    attesa('unita-misura/ordine', 'PUT', { ids: [3, 2] }, null);
    await riordina;
  });

  it("invia l'unità dell'attrezzatura con unitaMisuraId", async () => {
    const x = { nome: 'Terriccio', tipoCosto: 'Unitario' as const, costo: 8, unitaMisuraId: 3, attivo: true };
    const p = s.salvaAttrezzatura(x);
    attesa('attrezzature', 'POST', x);
    await p;
  });
});

describe('AnagraficheService: inviti', () => {
  let http: HttpTestingController;
  let s: AnagraficheService;
  const inviti = `${environment.apiBase}/api/v1/inviti`;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(AnagraficheService);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('legge (204 → null), genera e revoca l’invito di un dipendente', async () => {
    const url = `${base}/dipendenti/7/invito`;

    const assente = s.invito(7);
    const get = http.expectOne(url);
    expect(get.request.method).toBe('GET');
    get.flush(null, { status: 204, statusText: 'No Content' });
    expect(await assente).toBeNull();

    const genera = s.generaInvito(7);
    const post = http.expectOne(url);
    expect(post.request.method).toBe('POST');
    post.flush({ id: 1 });
    expect(await genera).toEqual({ id: 1 });

    const revoca = s.revocaInvito(7);
    const del = http.expectOne(url);
    expect(del.request.method).toBe('DELETE');
    del.flush(null);
    await revoca;
  });

  it('legge l’anteprima e accetta fuori dalle rotte di azienda', async () => {
    const anteprima = s.anteprimaInvito('abc');
    const get = http.expectOne(`${inviti}/abc`);
    expect(get.request.method).toBe('GET');
    get.flush({ aziendaId: 3 });
    await anteprima;

    const accetta = s.accettaInvito('abc');
    const post = http.expectOne(`${inviti}/abc/accetta`);
    expect(post.request.method).toBe('POST');
    post.flush({ aziendaId: 3 });
    expect(await accetta).toEqual({ aziendaId: 3 });
  });
});
