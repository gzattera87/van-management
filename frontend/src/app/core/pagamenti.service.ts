import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import type { Pagina, QueryElenco } from './modelli';

export interface Rata {
  percentuale: number;
  giorni: number;
  fineMese: boolean;
  /** Giorni del mese successivo, solo con fine mese. */
  giorniDopo: number;
}

export interface CondizionePagamento {
  id: number;
  nome: string;
  descrizione: string | null;
  predefinita: boolean;
  attivo: boolean;
  rate: Rata[];
  xmin: number;
}

export type CondizioneInput = Omit<CondizionePagamento, 'id' | 'xmin'> & { xmin?: number };

export interface ModalitaPagamento {
  id: number;
  nome: string;
  codice: string;
  predefinita: boolean;
  attivo: boolean;
  xmin: number;
}

export type ModalitaInput = Omit<ModalitaPagamento, 'id' | 'xmin'> & { xmin?: number };

/** Una scadenza calcolata dal server. */
export interface Scadenza {
  data: string;
  importo: number;
}

/** I codici "ModalitaPagamento" della fattura elettronica, gli stessi ammessi dal server. */
export const CODICI_PAGAMENTO: Record<string, string> = {
  MP01: 'Contanti',
  MP02: 'Assegno',
  MP03: 'Assegno circolare',
  MP04: 'Contanti presso Tesoreria',
  MP05: 'Bonifico',
  MP06: 'Vaglia cambiario',
  MP07: 'Bollettino bancario',
  MP08: 'Carta di pagamento',
  MP09: 'RID',
  MP10: 'RID utenze',
  MP11: 'RID veloce',
  MP12: 'Ri.Ba.',
  MP13: 'MAV',
  MP14: 'Quietanza erario',
  MP15: 'Giroconto su conti di contabilità speciale',
  MP16: 'Domiciliazione bancaria',
  MP17: 'Domiciliazione postale',
  MP18: 'Bollettino di c/c postale',
  MP19: 'SEPA Direct Debit',
  MP20: 'SEPA Direct Debit CORE',
  MP21: 'SEPA Direct Debit B2B',
  MP22: 'Trattenuta su somme già riscosse',
  MP23: 'PagoPA',
};

/** Il server ne accetta al massimo 200: bastano per le scelte nei documenti. */
const TUTTE = { pagina: '1', dimensione: '200', attivi: 'false' };

/** Condizioni e modalità di pagamento: le leggono Amministratore e Ufficio, le modifica l'Amministratore. */
@Injectable({ providedIn: 'root' })
export class PagamentiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  /** Cambia a ogni modifica, così le scelte già aperte si rileggono. */
  readonly versione = signal(0);

  private get<T>(p: string, params?: Record<string, string>) {
    return firstValueFrom(this.http.get<T>(this.azienda.url(p), { params }));
  }

  private async salva<T>(p: string, corpo: unknown, id?: number): Promise<T> {
    const url = this.azienda.url(id ? `${p}/${id}` : p);
    const r = await firstValueFrom(id ? this.http.put<T>(url, corpo) : this.http.post<T>(url, corpo));
    this.versione.update((v) => v + 1);
    return r;
  }

  /** `true` se era in uso ed è stata solo disattivata. */
  private async elimina(p: string): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.azienda.url(p)));
    this.versione.update((v) => v + 1);
    return r?.disattivato === true;
  }

  condizioni(q: QueryElenco) {
    return this.get<Pagina<CondizionePagamento>>('gestione/condizioni-pagamento', parametriElenco(q));
  }
  /** Tutte, disattivate comprese: chi sceglie decide quali mostrare. */
  async tutteLeCondizioni(): Promise<CondizionePagamento[]> {
    return (await this.get<Pagina<CondizionePagamento>>('gestione/condizioni-pagamento', TUTTE)).elementi;
  }
  condizione(id: number) {
    return this.get<CondizionePagamento>(`gestione/condizioni-pagamento/${id}`);
  }
  salvaCondizione(x: CondizioneInput, id?: number) {
    return this.salva<CondizionePagamento>('admin/condizioni-pagamento', x, id);
  }
  eliminaCondizione(id: number) {
    return this.elimina(`admin/condizioni-pagamento/${id}`);
  }
  /** Le scadenze di un documento di oggi da 1.000 €. */
  esempio(id: number) {
    return this.get<Scadenza[]>(`gestione/condizioni-pagamento/${id}/esempio`);
  }

  modalita(q: QueryElenco) {
    return this.get<Pagina<ModalitaPagamento>>('gestione/modalita-pagamento', parametriElenco(q));
  }
  async tutteLeModalita(): Promise<ModalitaPagamento[]> {
    return (await this.get<Pagina<ModalitaPagamento>>('gestione/modalita-pagamento', TUTTE)).elementi;
  }
  unaModalita(id: number) {
    return this.get<ModalitaPagamento>(`gestione/modalita-pagamento/${id}`);
  }
  salvaModalita(x: ModalitaInput, id?: number) {
    return this.salva<ModalitaPagamento>('admin/modalita-pagamento', x, id);
  }
  eliminaModalita(id: number) {
    return this.elimina(`admin/modalita-pagamento/${id}`);
  }
}

/** Come propone il server: il valore del cliente se è attivo, altrimenti il predefinito dell'azienda. */
export function proposto(elenco: { id: number; attivo: boolean; predefinita: boolean }[], delCliente: number | null) {
  return (elenco.find((x) => x.id === delCliente && x.attivo) ?? elenco.find((x) => x.predefinita))?.id ?? null;
}
