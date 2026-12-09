import { etichettaMese, euro } from './formati';
import type { ContrattoCanone, RiepilogoCliente } from './modelli';

const decimali2 = new Intl.NumberFormat('it-IT', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** Il campo mese ("2026-03") è valido: i contratti iniziano e finiscono a mesi interi. */
export const meseValido = (m: string): boolean => /^\d{4}-(0[1-9]|1[0-2])$/.test(m.trim());

/** "2026-03" → primo giorno del mese, "2026-03-01". */
export const inizioMese = (m: string): string => `${m.trim()}-01`;

/** "2026-02" → ultimo giorno del mese, "2026-02-28". */
export function fineMese(m: string): string {
  const [anno, mese] = m.trim().split('-').map(Number);
  return `${m.trim()}-${String(new Date(anno, mese, 0).getDate()).padStart(2, '0')}`;
}

/** "2026-03-01" → "2026-03". */
export const meseDaData = (d: string): string => d.slice(0, 7);

function etichetta(d: string) {
  const [anno, mese] = d.split('-').map(Number);
  return etichettaMese(anno, mese);
}

/** "350,00 € al mese · da gennaio 2026 · a tempo indeterminato". */
export function descrizioneCanone(c: Pick<ContrattoCanone, 'importoMensile' | 'dal' | 'al'>): string {
  return `${euro(c.importoMensile)} al mese · da ${etichetta(c.dal)} · ${c.al ? 'fino a ' + etichetta(c.al) : 'a tempo indeterminato'}`;
}

/** Di quanto il valore a consuntivo di quanto compreso supera il canone; null se non lo supera o il cliente non è a canone. */
export function eccessoConsuntivo(c: Pick<RiepilogoCliente, 'canone' | 'valoreConsuntivoCompreso'>): number | null {
  if (c.canone == null || c.valoreConsuntivoCompreso == null) return null;
  const eccesso = Math.round((c.valoreConsuntivoCompreso - c.canone) * 100) / 100;
  return eccesso > 0 ? eccesso : null;
}

/** "Consuntivo oltre il canone (+162,00)". */
export const testoConsuntivoOltreCanone = (eccesso: number): string => `Consuntivo oltre il canone (+${decimali2.format(eccesso)})`;
