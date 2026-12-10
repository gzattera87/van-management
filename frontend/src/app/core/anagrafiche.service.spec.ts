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
