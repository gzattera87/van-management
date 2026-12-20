/** Formattazioni comuni (it-IT). */

const formatoEuro = new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' });
export const euro = (v: number) => formatoEuro.format(v);

/** Data locale come yyyy-MM-dd (non UTC: a mezzanotte italiana toISOString darebbe il giorno prima). */
export function isoData(d: Date): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export const oggiIso = () => isoData(new Date());

const formatoData = new Intl.DateTimeFormat('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' });
/** yyyy-MM-dd → "05/12/2026". */
export const dataIt = (s: string) => {
  const [a, m, g] = s.split('-').map(Number);
  return formatoData.format(new Date(a, m - 1, g, 12));
};

const formatoDataOra = new Intl.DateTimeFormat('it-IT', { dateStyle: 'short', timeStyle: 'short' });
/** Istante ISO → data e ora locali. */
export const dataOraIt = (s: string) => formatoDataOra.format(new Date(s));

/** Valore di un campo numerico: null se vuoto o non valido (accetta la virgola). */
export function numero(v: unknown): number | null {
  if (v === null || v === undefined || v === '') return null;
  const n = Number(String(v).replace(',', '.'));
  return Number.isFinite(n) ? n : null;
}
