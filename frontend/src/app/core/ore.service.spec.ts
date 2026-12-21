import { describe, expect, it } from 'vitest';

import { DURATE_RAPIDE, etichettaCommessaOre, formatoMinuti } from './ore.service';
import { giorniFa } from './sincronizzazione.service';

describe('formatoMinuti', () => {
  it('scrive minuti, ore e ore con minuti', () => {
    expect([0, 45, 60, 90, 125, 480].map(formatoMinuti)).toEqual(['0 min', '45 min', '1 h', '1 h 30', '2 h 05', '8 h']);
  });
});

describe('durate rapide', () => {
  it('sono 30 minuti, 1, 2, 4 e 8 ore', () => {
    expect(DURATE_RAPIDE).toEqual([30, 60, 120, 240, 480]);
  });
});

describe('etichettaCommessaOre', () => {
  it('senza commessa è un’attività interna', () => {
    expect(etichettaCommessaOre({ commessaAnno: null, commessaNumero: null, commessaTitolo: null })).toBe('Attività interna');
  });

  it('con commessa mostra numero, anno e titolo', () => {
    expect(etichettaCommessaOre({ commessaAnno: 2027, commessaNumero: 7, commessaTitolo: 'Camper Rossi' })).toBe('7/2027 · Camper Rossi');
  });
});

describe('giorniFa', () => {
  it('conta all’indietro nel calendario locale, anche a cavallo del mese', () => {
    expect(giorniFa(0, new Date(2027, 2, 10))).toBe('2027-03-10');
    expect(giorniFa(27, new Date(2027, 2, 10))).toBe('2027-02-11');
    expect(giorniFa(-1, new Date(2027, 2, 31))).toBe('2027-04-01');
  });
});
