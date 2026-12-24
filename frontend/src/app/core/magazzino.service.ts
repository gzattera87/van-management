import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, scaricaFile } from './file';
import type { Pagina, QueryElenco } from './modelli';

export type TipoMovimento = 'Carico' | 'Prelievo' | 'Reso' | 'Rettifica' | 'Storno';

export interface Giacenza {
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  giacenza: number;
  impegnato: number;
  disponibile: number;
  scortaMinima: number | null;
  sottoScorta: boolean;
  costoMedio: number | null;
  valore: number | null;
  /** Ordinato ai fornitori e non ancora ricevuto. */
  inArrivo: number;
  consegnaPrevista: string | null;
}

export interface Impegno {
  commessaId: number;
  anno: number;
  numero: number;
  titolo: string;
  previsto: number;
  prelevato: number;
  impegnato: number;
}

export interface SchedaMagazzino {
  articolo: Giacenza;
  impegni: Impegno[];
}

export interface Movimento {
  id: number;
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  tipo: TipoMovimento;
  data: string;
  quantita: number;
  costoUnitario: number | null;
  valore: number | null;
  commessaId: number | null;
  commessaAnno: number | null;
  commessaNumero: number | null;
  causale: string | null;
  autore: string | null;
  creatoIl: string;
  stornoDiId: number | null;
  stornato: boolean;
}

export interface ValoreMagazzino {
  data: string;
  righe: unknown[];
  totale: number;
  senzaCosto: number;
}

/** Giacenze, movimenti e valore: area Gestione. */
@Injectable({ providedIn: 'root' })
export class MagazzinoService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p = ''): string {
    return this.azienda.url(`gestione/magazzino${p}`);
  }

  giacenze(q: QueryElenco): Promise<Pagina<Giacenza>> {
    return firstValueFrom(this.http.get<Pagina<Giacenza>>(this.url(), { params: parametriElenco(q) }));
  }
  scheda(articoloId: number): Promise<SchedaMagazzino> {
    return firstValueFrom(this.http.get<SchedaMagazzino>(this.url(`/${articoloId}`)));
  }
  movimenti(articoloId: number, pagina = 1): Promise<Pagina<Movimento>> {
    const params = { articoloId: String(articoloId), pagina: String(pagina) };
    return firstValueFrom(this.http.get<Pagina<Movimento>>(this.url('/movimenti'), { params }));
  }
  carico(x: { articoloId: number; quantita: number; costoUnitario: number | null; data: string; causale: string }) {
    return firstValueFrom(this.http.post<Movimento>(this.url('/carichi'), x));
  }
  rettifica(x: { articoloId: number; quantita: number; causale: string; data: string }) {
    return firstValueFrom(this.http.post<Movimento>(this.url('/rettifiche'), x));
  }
  storna(id: number) {
    return firstValueFrom(this.http.post<Movimento>(this.url(`/movimenti/${id}/storna`), {}));
  }
  valore(data: string): Promise<ValoreMagazzino> {
    return firstValueFrom(this.http.get<ValoreMagazzino>(this.url('/valore'), { params: { data } }));
  }
  async scaricaValore(data: string): Promise<void> {
    const r = await firstValueFrom(
      this.http.get(this.url('/valore/excel'), { params: { data }, observe: 'response', responseType: 'blob' }),
    );
    scaricaFile({
      blob: r.body!,
      nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), `magazzino-${data}.xlsx`),
    });
  }
}
