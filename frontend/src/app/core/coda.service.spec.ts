import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';

import { ATTESE_MS, attesa, rifiutato } from './coda.service';

describe('attesa tra i tentativi', () => {
  it('cresce e poi resta all’ultima', () => {
    expect([1, 2, 3, 4, 5, 20].map(attesa)).toEqual([...ATTESE_MS, ATTESE_MS[3], ATTESE_MS[3]]);
  });

  it('con zero tentativi vale la prima', () => {
    expect(attesa(0)).toBe(ATTESE_MS[0]);
  });
});

describe('rifiuto del server', () => {
  const errore = (status: number) => new HttpErrorResponse({ status });

  it('un 4xx sull’elemento resta da correggere', () => {
    expect([400, 404, 409, 422].every((s) => rifiutato(errore(s)))).toBe(true);
  });

  it('rete, server, sessione scaduta e limiti si riprovano', () => {
    expect([0, 500, 503, 401, 408, 429].some((s) => rifiutato(errore(s)))).toBe(false);
  });

  it('un errore qualunque non è un rifiuto', () => {
    expect(rifiutato(new Error('x'))).toBe(false);
  });
});
