import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import type { StatoCommessa, TipoCommessa } from './commesse.service';

export interface Costi {
  manodopera: number;
  materiali: number;
  altro: number;
  totale: number;
}

export interface ScostamentoArticolo {
  articoloId: number;
  descrizione: string;
  quantitaPrevista: number;
  quantita: number;
  costoPrevisto: number;
  costo: number;
  aMagazzino: boolean;
}

export interface ScostamentoLavorazione {
  tipoLavorazioneId: number | null;
  nome: string;
  minutiPrevisti: number;
  minuti: number;
  costoPrevisto: number;
  costo: number;
}

export interface Consuntivo {
  commessaId: number;
  /** Vista di Gestione: la manodopera è a costi standard. */
  stima: boolean;
  conPreventivo: boolean;
  ricavo: number;
  origineRicavo: 'Preventivo' | 'Fatturato' | 'DaFatturare';
  previsto: Costi;
  effettivo: Costi;
  marginePrevisto: number | null;
  margine: number;
  minutiPrevisti: number;
  minuti: number;
  /** Ore di collaboratori pagati a corpo su questa commessa: contano nelle ore, non nel costo. */
  minutiACorpo: number;
  parziale: boolean;
  mancanze: string[];
  residuo: number;
  chiuso: boolean;
  chiusoIl: string | null;
  chiusoDa: string | null;
  motivoRiapertura: string | null;
  articoli: ScostamentoArticolo[];
  lavorazioni: ScostamentoLavorazione[];
}

export type TipoCosto = 'LavorazioneEsterna' | 'AcquistoDiretto' | 'Altro';

export const ETICHETTA_TIPO_COSTO: Record<TipoCosto, string> = {
  LavorazioneEsterna: 'Lavorazione esterna',
  AcquistoDiretto: 'Acquisto diretto',
  Altro: 'Altro',
};

export interface DatiCosto {
  tipo: TipoCosto;
  descrizione: string;
  data: string;
  importo: number | null;
  fornitoreId: number | null;
  riferimento: string | null;
  /** Compenso a corpo del collaboratore: il fornitore lo mette il server. */
  collaboratoreId: number | null;
}

export interface CostoEsterno extends DatiCosto {
  id: number;
  importo: number;
  fornitore: string | null;
  collaboratore: string | null;
}

export interface RifCommessa {
  id: number;
  anno: number;
  numero: number;
  titolo: string;
  cliente: string;
}

export interface Cruscotto {
  stati: { stato: StatoCommessa; quante: number }[];
  inRitardo: { commessa: RifCommessa; consegnaPrevista: string; giorni: number }[];
  minutiPrevisti: number;
  minuti: number;
  residuo: number;
  consegnate: { commessa: RifCommessa; importo: number }[];
  fatturatoMese: number;
  senzaRegistrazioni: { commessa: RifCommessa; senzaOre: boolean; senzaPrelievi: boolean }[];
}

export interface Risultati {
  commesse: {
    commessa: RifCommessa;
    tipo: TipoCommessa;
    consegnatoIl: string;
    ricavo: number;
    costo: number;
    margine: number;
    provvisorio: boolean;
    parziale: boolean;
  }[];
  tipi: {
    tipo: TipoCommessa;
    quante: number;
    ricavo: number;
    costo: number;
    margine: number;
    provvisorio: boolean;
  }[];
  lavorazioni: {
    tipoLavorazioneId: number | null;
    nome: string;
    minutiPrevisti: number;
    minuti: number;
    percentuale: number | null;
  }[];
  attivitaInterne: { minuti: number; costo: number; minutiSenzaCosto: number; provvisorio: boolean };
}

/** Consuntivo, costi esterni e cruscotto. Il costo reale passa solo dalle rotte "admin". */
@Injectable({ providedIn: 'root' })
export class ConsuntivoService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private get<T>(percorso: string, params?: Record<string, string>): Promise<T> {
    return firstValueFrom(this.http.get<T>(this.azienda.url(percorso), { params }));
  }
  private post<T>(percorso: string, corpo: unknown): Promise<T> {
    return firstValueFrom(this.http.post<T>(this.azienda.url(percorso), corpo));
  }

  consuntivo(commessaId: number): Promise<Consuntivo> {
    const area = this.azienda.amministratore() ? 'admin' : 'gestione';
    return this.get(`${area}/commesse/${commessaId}/consuntivo`);
  }
  chiudi(commessaId: number, conferma: boolean): Promise<Consuntivo> {
    return this.post(`admin/commesse/${commessaId}/consuntivo/chiudi`, { conferma });
  }
  riapri(commessaId: number, motivo: string): Promise<Consuntivo> {
    return this.post(`admin/commesse/${commessaId}/consuntivo/riapri`, { motivo });
  }

  costi(commessaId: number): Promise<CostoEsterno[]> {
    return this.get(`gestione/commesse/${commessaId}/costi`);
  }
  salvaCosto(commessaId: number, x: DatiCosto, id: number | null): Promise<CostoEsterno> {
    const base = `gestione/commesse/${commessaId}/costi`;
    return id === null
      ? this.post(base, x)
      : firstValueFrom(this.http.put<CostoEsterno>(this.azienda.url(`${base}/${id}`), x));
  }
  eliminaCosto(commessaId: number, id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.azienda.url(`gestione/commesse/${commessaId}/costi/${id}`)));
  }

  cruscotto(): Promise<Cruscotto> {
    return this.get('gestione/cruscotto');
  }
  risultati(dal: string, al: string): Promise<Risultati> {
    return this.get('admin/cruscotto', { dal, al });
  }
}
