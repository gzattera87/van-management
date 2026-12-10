import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';

import { environment } from '../../environments/environment';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { anagraficaValida, ImportazioniService } from './importazioni.service';

const base = `${environment.apiBase}/api/v1/aziende/5/admin/importazioni`;

describe('ImportazioniService', () => {
  let http: HttpTestingController;
  let s: ImportazioniService;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(ImportazioniService);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  it('scarica il modello come blob con il nome del server', async () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    let scaricato = '';
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      scaricato = this.download;
    });
    const p = s.scaricaModello('mezzi');
    const r = http.expectOne(`${base}/mezzi/modello`);
    expect(r.request.method).toBe('GET');
    expect(r.request.responseType).toBe('blob');
    r.flush(new Blob(['x']), { headers: { 'Content-Disposition': 'attachment; filename=modello-mezzi.xlsx' } });
    await p;
    expect(scaricato).toBe('modello-mezzi.xlsx');
  });

  it('invia il file in multipart al campo "file"', async () => {
    const f = new File(['contenuto'], 'mezzi.xlsx');
    const p = s.anteprima('tipi-attivita', f);
    const r = http.expectOne(`${base}/tipi-attivita/anteprima`);
    expect(r.request.method).toBe('POST');
    const corpo = r.request.body as FormData;
    expect(corpo).toBeInstanceOf(FormData);
    expect((corpo.get('file') as File).name).toBe('mezzi.xlsx');
    r.flush({ elementi: [], valide: 0, errori: 0, giaPresenti: 0 });
    expect((await p).valide).toBe(0);
  });

  it('conferma gli elementi scelti in { elementi }', async () => {
    const elementi = [{ riga: 2, nome: 'Furgone', targa: 'AB123CD', costoKm: null }];
    const p = s.conferma('mezzi', elementi);
    const r = http.expectOne(`${base}/mezzi/conferma`);
    expect(r.request.method).toBe('POST');
    expect(r.request.body).toEqual({ elementi });
    r.flush({ creati: 1 });
    expect((await p).creati).toBe(1);
  });

  it('riconosce solo le anagrafiche previste', () => {
    expect(anagraficaValida('mezzi')).toBe(true);
    expect(anagraficaValida('interventi')).toBe(false);
    expect(anagraficaValida(null)).toBe(false);
  });

  it('conosce le unità di misura', async () => {
    expect(anagraficaValida('unita-misura')).toBe(true);
    const p = s.conferma('unita-misura', [{ riga: 2, sigla: 'bancale', descrizione: null }]);
    http.expectOne(`${base}/unita-misura/conferma`).flush({ creati: 1 });
    expect((await p).creati).toBe(1);
  });
});
