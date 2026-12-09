import { descrizioneCanone, eccessoConsuntivo, fineMese, inizioMese, meseDaData, meseValido, testoConsuntivoOltreCanone } from './canoni';

describe('canoni', () => {
  it('converte i mesi in date di inizio e fine contratto', () => {
    expect(inizioMese('2026-03')).toBe('2026-03-01');
    expect(fineMese('2026-03')).toBe('2026-03-31');
    expect(fineMese('2026-02')).toBe('2026-02-28');
    expect(fineMese('2028-02')).toBe('2028-02-29');
    expect(meseDaData('2026-03-01')).toBe('2026-03');
  });

  it('riconosce i mesi validi', () => {
    expect(meseValido('2026-03')).toBe(true);
    expect(meseValido('2026-13')).toBe(false);
    expect(meseValido('2026-3')).toBe(false);
    expect(meseValido('')).toBe(false);
  });

  it('descrive il contratto con il periodo', () => {
    expect(descrizioneCanone({ importoMensile: 350, dal: '2026-01-01', al: null })).toMatch(/350,00.*al mese · da gennaio 2026 · a tempo indeterminato/);
    expect(descrizioneCanone({ importoMensile: 350, dal: '2026-01-01', al: '2026-06-30' })).toMatch(/fino a giugno 2026/);
  });

  it('segnala il consuntivo oltre il canone solo quando lo supera', () => {
    expect(eccessoConsuntivo({ canone: 350, valoreConsuntivoCompreso: 512 })).toBe(162);
    expect(testoConsuntivoOltreCanone(162)).toBe('Consuntivo oltre il canone (+162,00)');
    expect(eccessoConsuntivo({ canone: 350, valoreConsuntivoCompreso: 350 })).toBeNull();
    expect(eccessoConsuntivo({ canone: 350, valoreConsuntivoCompreso: 200 })).toBeNull();
    expect(eccessoConsuntivo({ canone: null, valoreConsuntivoCompreso: null })).toBeNull();
    expect(eccessoConsuntivo({})).toBeNull();
  });
});
