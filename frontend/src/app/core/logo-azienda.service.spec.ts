import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Preferences } from '@capacitor/preferences';
import { vi } from 'vitest';

import { environment } from '../../environments/environment';
import { IGNORA_404 } from './errori';
import { LogoAziendaService } from './logo-azienda.service';

const URL_LOGO = `${environment.apiBase}/api/v1/aziende/5/logo`;
const png = (testo: string) => new Blob([testo], { type: 'image/png' });
const dataUrl = (testo: string) => `data:image/png;base64,${btoa(testo)}`;

describe('LogoAziendaService', () => {
  let http: HttpTestingController;
  let s: LogoAziendaService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(LogoAziendaService);
  });

  afterEach(() => http.verify());

  const richiesta = () => vi.waitFor((): TestRequest => http.expectOne(URL_LOGO));
  const salvata = async () => (await Preferences.get({ key: 'logoAzienda:5' })).value;
  const salva = (versione: string, contenuto: string) =>
    Preferences.set({ key: 'logoAzienda:5', value: JSON.stringify({ versione, dataUrl: dataUrl(contenuto) }) });
  /** Lascia finire le letture di Preferences: dopo, un'eventuale richiesta sarebbe già partita. */
  const attesa = () => new Promise((r) => setTimeout(r, 20));

  it('versione null: nessun logo e nessuna richiesta', async () => {
    const logo = s.logo(5, null);
    await attesa();
    http.expectNone(URL_LOGO);
    expect(logo()).toBeNull();
  });

  it('scarica una volta per versione e salva la copia locale', async () => {
    const primo = s.logo(5, 'v1');
    const secondo = s.logo(5, 'v1');
    const r = await richiesta();
    expect(r.request.responseType).toBe('blob');
    expect(r.request.context.get(IGNORA_404)).toBe(true);
    r.flush(png('uno'));
    await vi.waitFor(() => expect(primo()).toBe(dataUrl('uno')));
    expect(secondo).toBe(primo);
    expect(s.logo(5, 'v1')).toBe(primo);
    await vi.waitFor(async () => expect(await salvata()).toContain('v1'));
    await attesa();
    http.expectNone(URL_LOGO);
  });

  it('copia locale della stessa versione: nessuna richiesta (vale anche offline)', async () => {
    await salva('v1', 'locale');
    const logo = s.logo(5, 'v1');
    await vi.waitFor(() => expect(logo()).toBe(dataUrl('locale')));
    http.expectNone(URL_LOGO);
  });

  it('versione nuova: scarica di nuovo', async () => {
    await salva('v1', 'vecchio');
    const logo = s.logo(5, 'v2');
    (await richiesta()).flush(png('nuovo'));
    await vi.waitFor(() => expect(logo()).toBe(dataUrl('nuovo')));
    await vi.waitFor(async () => expect(await salvata()).toContain('v2'));
  });

  it('errore con copia locale: usa la copia', async () => {
    await salva('v1', 'vecchio');
    const logo = s.logo(5, 'v2');
    (await richiesta()).error(new ProgressEvent('error'));
    await vi.waitFor(() => expect(logo()).toBe(dataUrl('vecchio')));
  });

  it('errore senza copia locale: nessun logo, e alla richiesta successiva riprova', async () => {
    const logo = s.logo(5, 'v1');
    (await richiesta()).flush(null, { status: 404, statusText: 'Not Found' });
    await attesa();
    expect(logo()).toBeNull();

    s.logo(5, 'v1');
    (await richiesta()).flush(png('uno'));
  });

  it('invalida: toglie la copia e riscarica', async () => {
    await salva('v1', 'locale');
    const prima = s.logo(5, 'v1');
    await vi.waitFor(() => expect(prima()).not.toBeNull());

    await s.invalida(5);
    expect(await salvata()).toBeNull();
    s.logo(5, 'v1');
    (await richiesta()).flush(png('uno'));
  });
});
