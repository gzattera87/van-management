import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SwPush } from '@angular/service-worker';
import { AlertController } from '@ionic/angular';
import { environment } from '../../environments/environment';
import { NotificheService, ios } from './notifiche.service';

describe('NotificheService', () => {
  let http: HttpTestingController | undefined;
  const alert = { create: vi.fn() };

  function crea(swAttivo: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: SwPush, useValue: { isEnabled: swAttivo } },
        { provide: AlertController, useValue: alert },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(NotificheService);
  }

  beforeEach(() => {
    http = undefined;
    localStorage.clear();
    alert.create.mockReset();
  });

  afterEach(() => http?.verify());

  it('riconosce iPhone, iPad e iPad che si presenta come Mac', () => {
    expect(ios('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', 5)).toBe(true);
    expect(ios('Mozilla/5.0 (iPad; CPU OS 17_0 like Mac OS X)', 5)).toBe(true);
    expect(ios('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', 5)).toBe(true);
    expect(ios('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', 0)).toBe(false);
    expect(ios('Mozilla/5.0 (Linux; Android 15; Pixel 7)', 5)).toBe(false);
  });

  it('senza service worker le notifiche non sono disponibili e non si propone nulla', async () => {
    const s = crea(false);
    expect(s.stato()).toBe('non-supportate');
    await s.proponiDopoIntervento();
    expect(alert.create).not.toHaveBeenCalled();
    expect(await s.attiva()).toBe(false);
  });

  it('al logout toglie il dispositivo registrato', async () => {
    const s = crea(false);
    localStorage.setItem('tokenFcm', 'tok:abc');
    const fatto = s.rimuoviDispositivo();
    const req = http!.expectOne(`${environment.apiBase}/api/v1/dispositivi/tok%3Aabc`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
    await fatto;
    expect(localStorage.getItem('tokenFcm')).toBeNull();
  });

  it('senza dispositivo registrato il logout non chiama il server', async () => {
    await crea(false).rimuoviDispositivo();
  });
});
