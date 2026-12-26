import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, type FileScaricato } from './file';

export type Verso = 'Incasso' | 'Pagamento';
export type Metodo = 'Bonifico' | 'Contanti' | 'Carta' | 'Altro';
export const METODI: Metodo[] = ['Bonifico', 'Contanti', 'Carta', 'Altro'];

export interface VoceScadenza {
  id: number;
  verso: Verso;
  data: string;
  descrizione: string;
  soggettoId: number | null;
  soggetto: string | null;
  fatturaId: number | null;
  fatturaFornitoreId: number | null;
  importo: number;
  pagato: number;
  residuo: number;
  scaduta: boolean;
  sollecitataIl: string | null;
  inSerie: boolean;
  note: string | null;
  /** Modalità prevista, dalla fattura o dal fornitore. */
  modalita: string | null;
  metodoProposto: Metodo;
}

export interface ElencoScadenze {
  elementi: VoceScadenza[];
  totale: number;
  totaleResiduo: number;
  totaleScaduto: number;
}

export interface Pagamento {
  id: number;
  data: string;
  importo: number;
  metodo: Metodo;
  note: string | null;
  compensazione: boolean;
  autore: string | null;
}

export interface SchedaScadenza {
  scadenza: VoceScadenza;
  pagamenti: Pagamento[];
}

export interface ScadenzaLibera {
  verso: Verso;
  descrizione: string;
  data: string;
  importo: number;
  soggettoId: number | null;
  note: string | null;
  ripetiFino?: string | null;
  tutteLeSuccessive?: boolean;
}

export interface Sollecito {
  destinatario: string | null;
  oggetto: string;
  testo: string;
  sollecitataIl: string;
}

export interface Previsione {
  saldoIniziale: number;
  scadute: { incassi: number; pagamenti: number };
  settimane: { dal: string; al: string; incassi: number; pagamenti: number; saldo: number }[];
  /** Netto degli stipendi non pagati: c'è solo nella previsione dell'Amministratore. */
  stipendi?: number;
}

export interface FiltroScadenze {
  verso?: Verso;
  stato?: 'Aperte' | 'Scadute' | 'Saldate' | 'Tutte';
  q?: string;
  soggettoId?: number;
  commessaId?: number;
  modalitaId?: number;
  pagina?: number;
  dimensione?: number;
}

export interface FatturaFornitoreElenco {
  id: number;
  tipoDocumento: string;
  numero: string;
  data: string;
  fornitoreId: number;
  fornitore: string;
  totale: number;
  residuo: number;
  daFile: boolean;
}

export interface ElencoFattureFornitore {
  elementi: FatturaFornitoreElenco[];
  totale: number;
  ultimaImportazione: string | null;
}

export interface NuovaFatturaFornitore {
  fornitoreId: number;
  numero: string;
  data: string;
  imponibile: number;
  iva: number;
  tipoDocumento: string;
  ordineId: number | null;
  scadenze: { data: string; importo: number }[] | null;
}

export interface AnteprimaFattura {
  chiave: string;
  file: string;
  stato: 'Valido' | 'Errore' | 'GiaPresente';
  errori: string[];
  fornitoreId: number | null;
  fornitore: string | null;
  nuovoFornitore: boolean;
  partitaIva: string | null;
  tipoDocumento: string | null;
  numero: string | null;
  data: string | null;
  imponibile: number;
  iva: number;
  totale: number;
  scadenze: { data: string; importo: number }[];
  /** Il file non le indica: vengono dalla condizione di pagamento del fornitore. */
  scadenzeCalcolate: boolean;
  ordini: { id: number; numero: string; totale: number }[];
}

export interface SceltaImportazione {
  chiave: string;
  ordineId: number | null;
  escludi: boolean;
}

export interface EsitoImportazioneFatture {
  registrate: number;
  scartate: { file: string; numero: string | null; motivo: string }[];
}

/** Scadenze, pagamenti e fatture dei fornitori dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class ScadenzarioService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p: string): string {
    return this.azienda.url(`gestione/${p}`);
  }

  elenco(f: FiltroScadenze): Promise<ElencoScadenze> {
    const params = Object.fromEntries(Object.entries(f).filter(([, v]) => v !== undefined && v !== ''));
    return firstValueFrom(this.http.get<ElencoScadenze>(this.url('scadenze'), { params }));
  }
  scheda(id: number): Promise<SchedaScadenza> {
    return firstValueFrom(this.http.get<SchedaScadenza>(this.url(`scadenze/${id}`)));
  }
  crea(x: ScadenzaLibera): Promise<{ id: number; quante: number }> {
    return firstValueFrom(this.http.post<{ id: number; quante: number }>(this.url('scadenze'), x));
  }
  salva(id: number, x: ScadenzaLibera): Promise<{ quante: number }> {
    return firstValueFrom(this.http.put<{ quante: number }>(this.url(`scadenze/${id}`), x));
  }
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`scadenze/${id}`)));
  }
  paga(id: number, x: { importo: number; data: string; metodo: Metodo; note: string | null }): Promise<SchedaScadenza> {
    return firstValueFrom(this.http.post<SchedaScadenza>(this.url(`scadenze/${id}/pagamenti`), x));
  }
  annullaPagamento(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`pagamenti/${id}`)));
  }
  compensa(scadenzaId: number, notaId: number): Promise<SchedaScadenza> {
    return firstValueFrom(this.http.post<SchedaScadenza>(this.url('scadenze/compensa'), { scadenzaId, notaId }));
  }
  sollecita(id: number): Promise<Sollecito> {
    return firstValueFrom(this.http.post<Sollecito>(this.url(`scadenze/${id}/sollecitata`), {}));
  }
  previsione(saldo: number): Promise<Previsione> {
    // L'Amministratore ha la sua, con il totale degli stipendi.
    const url = this.azienda.url(`${this.azienda.amministratore() ? 'admin' : 'gestione'}/scadenze/previsione`);
    return firstValueFrom(this.http.get<Previsione>(url, { params: { settimane: 12, saldo } }));
  }
  async registro(dal: string, al: string): Promise<FileScaricato> {
    const r = await firstValueFrom(
      this.http.get(this.url('pagamenti/registro'), {
        params: { dal, al },
        observe: 'response',
        responseType: 'blob',
      }),
    );
    return {
      blob: r.body!,
      nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), 'incassi-pagamenti.xlsx'),
    };
  }

  // --- Fatture dei fornitori ---

  fatture(q: string, pagina: number): Promise<ElencoFattureFornitore> {
    const params: Record<string, string | number> = { pagina };
    if (q.trim()) params['q'] = q.trim();
    return firstValueFrom(this.http.get<ElencoFattureFornitore>(this.url('fatture-fornitori'), { params }));
  }
  creaFattura(x: NuovaFatturaFornitore): Promise<unknown> {
    return firstValueFrom(this.http.post(this.url('fatture-fornitori'), x));
  }
  eliminaFattura(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`fatture-fornitori/${id}`)));
  }
  anteprima(file: File[]): Promise<AnteprimaFattura[]> {
    return firstValueFrom(
      this.http.post<AnteprimaFattura[]>(this.url('fatture-fornitori/importazione/anteprima'), modulo(file)),
    );
  }
  conferma(file: File[], scelte: SceltaImportazione[]): Promise<EsitoImportazioneFatture> {
    const dati = modulo(file);
    dati.append('scelte', JSON.stringify(scelte));
    return firstValueFrom(
      this.http.post<EsitoImportazioneFatture>(this.url('fatture-fornitori/importazione/conferma'), dati),
    );
  }
}

function modulo(file: File[]): FormData {
  const dati = new FormData();
  for (const f of file) dati.append('file', f, f.name);
  return dati;
}
