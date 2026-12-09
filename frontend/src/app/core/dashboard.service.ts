import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { TipoCosto } from './modelli';

/** Intervallo di mesi "yyyy-MM", estremi compresi. */
export interface IntervalloMesi { dal: string; al: string }

export interface AndamentoMese { mese: string; imponibile: number; minuti: number; provvisorio: boolean; imponibileAnnoPrima: number }
export interface DashboardCliente { clienteId: number; nome: string; imponibile: number; minuti: number; euroOra: number | null }
export interface DashboardAttivita { tipoAttivitaId: number; nome: string; minuti: number; importo: number }
/** `costoInterno` e `margine` sono null per chi non ha il costo interno orario: le sue ore sono escluse dal margine. */
export interface DashboardDipendente {
  dipendenteId: number; nome: string; minuti: number; importoManodopera: number; costoInterno: number | null; margine: number | null;
}
export interface DashboardTrasferte { km: number; importo: number; incidenzaPercentuale: number }
export interface DashboardAttrezzatura { attrezzaturaId: number; nome: string; tipoCosto: TipoCosto; quantita: number; importo: number }

export interface Dashboard {
  andamento: AndamentoMese[];
  clienti: DashboardCliente[];
  attivita: DashboardAttivita[];
  dipendenti: DashboardDipendente[];
  trasferte: DashboardTrasferte;
  attrezzature: DashboardAttrezzatura[];
}

/** Indicatori della Dashboard (solo Amministratore), per un intervallo di mesi. */
@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private get<T>(voce: string, i: IntervalloMesi) {
    return firstValueFrom(this.http.get<T>(this.azienda.url(`admin/dashboard/${voce}`), { params: { dal: i.dal, al: i.al } }));
  }

  async leggi(i: IntervalloMesi): Promise<Dashboard> {
    const [andamento, clienti, attivita, dipendenti, trasferte, attrezzature] = await Promise.all([
      this.get<AndamentoMese[]>('andamento', i),
      this.get<DashboardCliente[]>('clienti', i),
      this.get<DashboardAttivita[]>('attivita', i),
      this.get<DashboardDipendente[]>('dipendenti', i),
      this.get<DashboardTrasferte>('trasferte', i),
      this.get<DashboardAttrezzatura[]>('attrezzature', i),
    ]);
    return { andamento, clienti, attivita, dipendenti, trasferte, attrezzature };
  }
}

/** Date → "yyyy-MM" (locale). */
export const chiaveMese = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;

/** "2026-03" spostato di `n` mesi. */
export function spostaMese(mese: string, n: number): string {
  const [a, m] = mese.split('-').map(Number);
  return chiaveMese(new Date(a, m - 1 + n, 1));
}

export type Preimpostato = '12mesi' | 'anno' | 'annoScorso';

/** Intervalli rapidi: ultimi 12 mesi (predefinito), anno in corso, anno scorso. */
export function intervalloPreimpostato(p: Preimpostato, oggi = new Date()): IntervalloMesi {
  const anno = oggi.getFullYear();
  switch (p) {
    case 'anno': return { dal: `${anno}-01`, al: chiaveMese(oggi) };
    case 'annoScorso': return { dal: `${anno - 1}-01`, al: `${anno - 1}-12` };
    default: return { dal: spostaMese(chiaveMese(oggi), -11), al: chiaveMese(oggi) };
  }
}

export interface Kpi {
  imponibile: number;
  minuti: number;
  /** Imponibile ÷ ore del periodo; null senza ore. */
  euroOra: number | null;
  /** Somma dei margini dei dipendenti con costo interno; null se nessuno ce l'ha. */
  margine: number | null;
  /** Percentuale (intera) delle ore coperta dal margine; null senza ore. */
  coperturaMargine: number | null;
  provvisorio: boolean;
}

const arrotonda2 = (v: number) => Math.round(v * 100) / 100;

/** Card in alto: totali dell'andamento e margine sulla manodopera con la quota di ore su cui è calcolato. */
export function calcolaKpi(andamento: AndamentoMese[], dipendenti: DashboardDipendente[]): Kpi {
  const imponibile = arrotonda2(andamento.reduce((s, m) => s + m.imponibile, 0));
  const minuti = andamento.reduce((s, m) => s + m.minuti, 0);
  const coperti = dipendenti.filter((d) => d.margine !== null);
  const minutiDipendenti = dipendenti.reduce((s, d) => s + d.minuti, 0);
  return {
    imponibile,
    minuti,
    euroOra: minuti ? arrotonda2(imponibile * 60 / minuti) : null,
    margine: coperti.length ? arrotonda2(coperti.reduce((s, d) => s + d.margine!, 0)) : null,
    coperturaMargine: minutiDipendenti ? Math.round(coperti.reduce((s, d) => s + d.minuti, 0) * 100 / minutiDipendenti) : null,
    provvisorio: andamento.some((m) => m.provvisorio),
  };
}

/** "Margine calcolato sul 78% delle ore" quando una parte delle ore è esclusa; null se coperte tutte (o nessuna ora). */
export function testoCoperturaMargine(k: Kpi): string | null {
  if (k.coperturaMargine === null || k.coperturaMargine === 100) return null;
  if (k.margine === null) return 'Nessun dipendente ha il costo interno orario: margine non calcolabile';
  return `Margine calcolato sul ${k.coperturaMargine}% delle ore`;
}

export type Direzione = 'asc' | 'desc';

/** Ordina una copia delle righe per `chiave`: numeri e testi (it-IT); i null vanno sempre in fondo. */
export function ordina<T>(righe: readonly T[], chiave: keyof T, direzione: Direzione): T[] {
  const segno = direzione === 'asc' ? 1 : -1;
  return [...righe].sort((a, b) => {
    const x = a[chiave];
    const y = b[chiave];
    if (x === y) return 0;
    if (x === null || x === undefined) return 1;
    if (y === null || y === undefined) return -1;
    if (typeof x === 'number' && typeof y === 'number') return (x - y) * segno;
    return String(x).localeCompare(String(y), 'it') * segno;
  });
}
