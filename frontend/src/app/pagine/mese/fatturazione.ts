import { dataIt, euro } from '../../core/formati';
import { Fatturazione, StatoPeriodo, TipoAnomalia } from '../../core/modelli';

/** Etichetta e colore del badge di fatturazione; null se non c'è nulla da dire (mese non chiuso e mai fatturato). */
export function badgeFatturazione(f: Fatturazione, stato: StatoPeriodo): { testo: string; colore: string } | null {
  switch (f.stato) {
    case 'Fatturato':
      return { testo: `Fatturato${f.numeroFattura ? ' n. ' + f.numeroFattura : ''}`, colore: 'success' };
    case 'NonDaFatturare':
      return { testo: 'Non da fatturare', colore: 'medium' };
    default:
      return stato === 'Chiuso' ? { testo: 'Da fatturare', colore: 'warning' } : null;
  }
}

/** "Totale cambiato: fatturati 1.506,16 €, ora 1.590,34 €". */
export function avvisoTotaleCambiato(f: Fatturazione, totale: number): string {
  return `Totale cambiato: fatturati ${euro(f.totaleFatturato ?? 0)}, ora ${euro(totale)}`;
}

export function dettaglioFattura(f: Fatturazione): string {
  return f.stato === 'Fatturato' && f.numeroFattura
    ? `Fattura ${f.numeroFattura}${f.dataFattura ? ' del ' + dataIt(f.dataFattura) : ''}`
    : '';
}

export const ETICHETTE_STATO: Record<StatoPeriodo, string> = { Aperto: 'Aperto', InVerifica: 'In verifica', Chiuso: 'Chiuso' };

export const ETICHETTE_ANOMALIE: Record<TipoAnomalia, string> = {
  ClienteDaVerificare: 'Clienti da verificare',
  GiornoSenzaOre: 'Giorni senza ore',
  DistanzaMancante: 'Distanze mancanti',
  TrasfertaDoppia: 'Possibili trasferte doppie',
  GiornataLunga: 'Giornate oltre 10 ore',
  PrezziNonAggiornati: 'Prezzi non aggiornati',
  PropostaInAttesa: 'Proposte di squadra non confermate',
};
