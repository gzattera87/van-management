/** Formattazioni comuni (it-IT). */

/** Durata in minuti come "2 h 30", "2 h", "45 min". */
export function durata(minuti: number): string {
  const h = Math.floor(minuti / 60);
  const m = minuti % 60;
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${String(m).padStart(2, '0')}`;
}

const formatoEuro = new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' });
export const euro = (v: number) => formatoEuro.format(v);

const formatoNumero = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 2 });
export const numeroIt = (v: number) => formatoNumero.format(v);

/** Data locale come yyyy-MM-dd (non UTC: a mezzanotte italiana toISOString darebbe il giorno prima). */
export function isoData(d: Date): string {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export const oggiIso = () => isoData(new Date());

/** yyyy-MM-dd → Date locale a mezzogiorno (al riparo dai cambi d'ora). */
export function daIso(s: string): Date {
  const [a, m, g] = s.split('-').map(Number);
  return new Date(a, m - 1, g, 12);
}

export function spostaGiorni(s: string, giorni: number): string {
  const d = daIso(s);
  d.setDate(d.getDate() + giorni);
  return isoData(d);
}

const formatoGiorno = new Intl.DateTimeFormat('it-IT', { weekday: 'short', day: 'numeric', month: 'short' });
const formatoMese = new Intl.DateTimeFormat('it-IT', { month: 'long', year: 'numeric' });

/** "Oggi", "Ieri" o "lun 7 dic". */
export function etichettaGiorno(s: string): string {
  const oggi = oggiIso();
  if (s === oggi) return 'Oggi';
  if (s === spostaGiorni(oggi, -1)) return 'Ieri';
  return formatoGiorno.format(daIso(s));
}

/** "dicembre 2026". */
export const etichettaMese = (anno: number, mese: number) => formatoMese.format(new Date(anno, mese - 1, 1));

/** Mese da chiudere proposto all'apertura: il precedente fino al 15, poi il corrente. */
export function meseDiLavoro(oggi = new Date()): { anno: number; mese: number } {
  const d = new Date(oggi.getFullYear(), oggi.getMonth() - (oggi.getDate() <= 15 ? 1 : 0), 1);
  return { anno: d.getFullYear(), mese: d.getMonth() + 1 };
}

const formatoData = new Intl.DateTimeFormat('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' });
/** yyyy-MM-dd → "05/12/2026". */
export const dataIt = (s: string) => formatoData.format(daIso(s));

/** "08:00:00" → "8:00". */
export const oraBreve = (s: string) => s.slice(0, 5).replace(/^0/, '');

/** Data e ora locali come "09/12 alle 07:42" (età dei dati offline). */
export function giornoEOra(d: Date): string {
  const due = (n: number) => String(n).padStart(2, '0');
  return `${due(d.getDate())}/${due(d.getMonth() + 1)} alle ${due(d.getHours())}:${due(d.getMinutes())}`;
}
