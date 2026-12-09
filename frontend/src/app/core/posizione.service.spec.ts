import { TestBed } from '@angular/core/testing';

import type { ClienteOperatore } from './modelli';
import { PosizioneService, distanzaMetri, indirizzoPiuVicino } from './posizione.service';

const indirizzo = (id: number, latitudine: number | null, longitudine: number | null) => ({
  id, etichetta: null, indirizzoCompleto: `Indirizzo ${id}`, latitudine, longitudine, noteAccesso: null, predefinito: true,
});
// Monza, Villa Reale: punto di riferimento.
const qui = { latitudine: 45.5845, longitudine: 9.2744 };
/** Spostamento verso nord di `metri` (1° di latitudine ≈ 111 195 m). */
const anord = (metri: number) => qui.latitudine + metri / 111_195;

describe('distanzaMetri (Haversine)', () => {
  it('zero sullo stesso punto e simmetrica', () => {
    expect(distanzaMetri(qui, qui)).toBe(0);
    const altro = { latitudine: 45.4642, longitudine: 9.19 };
    expect(distanzaMetri(qui, altro)).toBeCloseTo(distanzaMetri(altro, qui), 6);
  });

  it('distanze note: Monza–Milano Duomo circa 14,9 km, 1° di latitudine circa 111,2 km', () => {
    expect(distanzaMetri(qui, { latitudine: 45.4642, longitudine: 9.19 }) / 1000).toBeCloseTo(14.9, 0);
    expect(distanzaMetri({ latitudine: 0, longitudine: 0 }, { latitudine: 1, longitudine: 0 })).toBeCloseTo(111_195, -1);
  });

  it('precisa a scala di cantiere: 80 m verso nord', () => {
    expect(distanzaMetri(qui, { latitudine: anord(80), longitudine: qui.longitudine })).toBeCloseTo(80, 0);
  });
});

describe('indirizzoPiuVicino', () => {
  const clienti: ClienteOperatore[] = [
    { id: 1, nome: 'Giulia Verdi', indirizzi: [indirizzo(10, anord(250), qui.longitudine), indirizzo(11, anord(80), qui.longitudine)] },
    { id: 2, nome: 'Condominio Le Rose', indirizzi: [indirizzo(20, anord(150), qui.longitudine)] },
    { id: 3, nome: 'Senza coordinate', indirizzi: [indirizzo(30, null, null)] },
    { id: 4, nome: 'Lontano', indirizzi: [indirizzo(40, anord(301), qui.longitudine)] },
  ];

  it('sceglie il più vicino tra quelli entro 300 m', () => {
    const v = indirizzoPiuVicino(clienti, qui)!;
    expect(v.cliente.id).toBe(1);
    expect(v.indirizzo.id).toBe(11);
    expect(v.metri).toBeCloseTo(80, 0);
  });

  it('null se nessun indirizzo è entro 300 m; gli indirizzi senza coordinate non contano', () => {
    expect(indirizzoPiuVicino([clienti[2], clienti[3]], qui)).toBeNull();
    expect(indirizzoPiuVicino([], qui)).toBeNull();
  });

  it('300 m esatti sono ancora "vicino"', () => {
    const alLimite: ClienteOperatore = { id: 5, nome: 'Al limite', indirizzi: [indirizzo(50, anord(299.9), qui.longitudine)] };
    expect(indirizzoPiuVicino([alLimite], qui)?.indirizzo.id).toBe(50);
  });
});

describe('PosizioneService', () => {
  const originale = Object.getOwnPropertyDescriptor(navigator, 'geolocation');
  afterEach(() => {
    if (originale) Object.defineProperty(navigator, 'geolocation', originale);
    else delete (navigator as { geolocation?: unknown }).geolocation;
  });

  function simulaGps(esito: (ok: PositionCallback, ko: PositionErrorCallback) => void) {
    const getCurrentPosition = vi.fn((ok: PositionCallback, ko: PositionErrorCallback) => esito(ok, ko));
    Object.defineProperty(navigator, 'geolocation', { value: { getCurrentPosition }, configurable: true });
    return getCurrentPosition;
  }

  it('propone il cliente vicino dalla posizione del dispositivo', async () => {
    simulaGps((ok) => ok({ coords: { latitude: anord(80), longitude: qui.longitudine } } as GeolocationPosition));
    const s = TestBed.inject(PosizioneService);
    const clienti: ClienteOperatore[] = [{ id: 1, nome: 'Giulia Verdi', indirizzi: [indirizzo(11, anord(100), qui.longitudine)] }];
    expect((await s.vicino(clienti))?.indirizzo.id).toBe(11);
  });

  it('permesso negato: non lo richiede più nella sessione', async () => {
    const gps = simulaGps((_, ko) => ko({ code: 1, message: 'User denied Geolocation' } as GeolocationPositionError));
    const s = TestBed.inject(PosizioneService);
    expect(await s.posizione()).toBeNull();
    expect(await s.posizione()).toBeNull();
    expect(gps).toHaveBeenCalledTimes(1);
  });

  it('nessun cliente con coordinate: non legge la posizione', async () => {
    const gps = simulaGps((ok) => ok({ coords: { latitude: 0, longitude: 0 } } as GeolocationPosition));
    const s = TestBed.inject(PosizioneService);
    expect(await s.vicino([{ id: 3, nome: 'X', indirizzi: [indirizzo(30, null, null)] }])).toBeNull();
    expect(gps).not.toHaveBeenCalled();
  });
});
