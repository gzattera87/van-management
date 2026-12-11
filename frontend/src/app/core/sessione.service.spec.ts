import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { Me } from './modelli';
import { SessioneService } from './sessione.service';

const url = `${environment.apiBase}/api/v1/me`;
const me: Me = {
  id: 1, email: 'luca@test.it', nomeVisualizzato: 'Luca', gestorePiattaforma: false,
  aziende: [{ id: 1, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Operatore', registraOre: true, logoVersione: null }],
};

describe('SessioneService', () => {
  let http: HttpTestingController;
  let s: SessioneService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(SessioneService);
  });

  afterEach(() => http.verify());

  it('senza rete si apre con l\'ultimo profilo letto', async () => {
    const online = s.carica();
    http.expectOne(url).flush(me);
    await online;

    s.me.set(null);
    const offline = s.carica();
    http.expectOne(url).error(new ProgressEvent('error'), { status: 0 });
    expect(await offline).toEqual(me);
    expect(s.me()).toEqual(me);
  });

  it('senza profilo salvato, o con un errore del server, l\'errore resta', async () => {
    const offline = s.carica();
    http.expectOne(url).error(new ProgressEvent('error'), { status: 0 });
    await expect(offline).rejects.toMatchObject({ status: 0 });

    const ok = s.carica();
    http.expectOne(url).flush(me);
    await ok;
    const negato = s.carica();
    http.expectOne(url).flush(null, { status: 401, statusText: 'Unauthorized' });
    await expect(negato).rejects.toMatchObject({ status: 401 });
  });

  it('all\'uscita il profilo salvato si cancella', async () => {
    const p = s.carica();
    http.expectOne(url).flush(me);
    await p;
    s.svuota();
    const offline = s.carica();
    http.expectOne(url).error(new ProgressEvent('error'), { status: 0 });
    await expect(offline).rejects.toMatchObject({ status: 0 });
  });
});
