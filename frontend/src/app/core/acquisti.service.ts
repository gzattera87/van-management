import { HttpClient, HttpContext, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { IGNORA_404 } from './errori';
import { nomeDaContentDisposition, type FileScaricato } from './file';
import type { Pagina, QueryElenco } from './modelli';

export type StatoOrdine = 'Bozza' | 'Inviato' | 'Chiuso' | 'Annullato';

export interface RigaFabbisogno {
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  impegnato: number;
  scortaMinima: number | null;
  giacenza: number;
  inArrivo: number;
  daOrdinare: number;
  codiceFornitore: string | null;
  prezzo: number | null;
  dataBisogno: string | null;
}

export interface GruppoFabbisogno {
  /** Null: articoli senza un fornitore preferito. */
  fornitoreId: number | null;
  fornitore: string | null;
  righe: RigaFabbisogno[];
}

export interface OrdineElenco {
  id: number;
  anno: number;
  numero: number;
  stato: StatoOrdine;
  fornitoreId: number;
  fornitore: string;
  data: string;
  consegnaPrevista: string | null;
  totale: number;
  inRitardo: boolean;
  ricevutoInParte: boolean;
}

export interface RigaOrdine {
  id: number;
  articoloId: number | null;
  codice: string | null;
  gestito: boolean;
  commessaId: number | null;
  commessa: string | null;
  codiceFornitore: string | null;
  descrizione: string;
  unitaMisura: string | null;
  quantita: number;
  prezzoUnitario: number;
  scontoPercento: number;
  importo: number;
  ricevuto: number;
  costoNetto: number;
}

export interface Arrivo {
  id: number;
  data: string;
  riferimentoDdt: string | null;
  annullato: boolean;
  autore: string | null;
  creatoIl: string;
  righe: { rigaOrdineId: number; descrizione: string; quantita: number; costoUnitario: number }[];
}

/** Importi e totale li calcola il server. */
export interface Ordine {
  id: number;
  anno: number;
  numero: number;
  stato: StatoOrdine;
  fornitoreId: number;
  fornitore: string;
  data: string;
  consegnaPrevista: string | null;
  note: string | null;
  totale: number;
  inviatoIl: string | null;
  inRitardo: boolean;
  /** Da rimandare al salvataggio: il server rifiuta se l'ordine è cambiato nel frattempo. */
  xmin: number;
  righe: RigaOrdine[];
  arrivi: Arrivo[];
}

export interface RigaOrdineInput {
  articoloId: number | null;
  commessaId: number | null;
  codiceFornitore: string | null;
  descrizione: string | null;
  unitaMisura: string | null;
  quantita: number;
  prezzoUnitario: number | null;
  scontoPercento: number;
}

export interface OrdineInput {
  fornitoreId: number;
  data: string | null;
  consegnaPrevista: string | null;
  note: string | null;
  righe: RigaOrdineInput[];
  xmin?: number;
}

export interface PropostaRiga {
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  codiceFornitore: string | null;
  prezzo: number;
}

export interface PrezzoDaAggiornare {
  articoloId: number;
  codice: string;
  descrizione: string;
  fornitoreId: number;
  prezzoAttuale: number;
  prezzoNuovo: number;
  codiceFornitore: string | null;
  giorniConsegna: number | null;
  preferito: boolean;
}

export interface ArrivoInput {
  data: string;
  riferimentoDdt: string | null;
  righe: { rigaOrdineId: number; quantita: number; costoUnitario: number | null }[];
  conferma: boolean;
}

export interface AcquistiCommessa {
  materiali: {
    articoloId: number;
    codice: string;
    descrizione: string;
    unita: string;
    daPrelevare: number;
    giacenza: number;
    inArrivo: number;
    consegnaPrevista: string | null;
    mancante: number;
  }[];
  ordinati: {
    ordineId: number;
    anno: number;
    numero: number;
    stato: StatoOrdine;
    fornitore: string;
    descrizione: string;
    unita: string | null;
    quantita: number;
    ricevuto: number;
    consegnaPrevista: string | null;
  }[];
}

/** Il server chiede conferma perché è arrivato più dell'ordinato. */
export function oltreOrdinato(e: unknown): string | null {
  if (!(e instanceof HttpErrorResponse) || e.status !== 409) return null;
  const p = e.error as { type?: string; title?: string } | null;
  return p?.type === 'oltre-ordinato' ? (p.title ?? 'È più dell’ordinato') : null;
}

/** Cosa ordinare, ordini ai fornitori e arrivi: area Gestione. */
@Injectable({ providedIn: 'root' })
export class AcquistiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p: string): string {
    return this.azienda.url(`gestione/acquisti${p}`);
  }
  private get<T>(p: string, params?: Record<string, string>): Promise<T> {
    return firstValueFrom(this.http.get<T>(this.url(p), { params }));
  }
  private post<T>(p: string, corpo: unknown = {}): Promise<T> {
    return firstValueFrom(this.http.post<T>(this.url(p), corpo));
  }

  daOrdinare() {
    return this.get<GruppoFabbisogno[]>('/da-ordinare');
  }
  delCommessa(commessaId: number) {
    return this.get<AcquistiCommessa>(`/commesse/${commessaId}`);
  }
  ordini(q: QueryElenco): Promise<Pagina<OrdineElenco>> {
    return firstValueFrom(this.http.get<Pagina<OrdineElenco>>(this.url('/ordini'), { params: parametriElenco(q) }));
  }
  async inRitardo(): Promise<OrdineElenco[]> {
    const params = { inRitardo: 'true', ordina: 'consegnaPrevista', dimensione: '200' };
    return (await this.get<Pagina<OrdineElenco>>('/ordini', params)).elementi;
  }
  async delFornitore(fornitoreId: number): Promise<Pagina<OrdineElenco>> {
    return this.get<Pagina<OrdineElenco>>('/ordini', { fornitoreId: String(fornitoreId) });
  }
  ordine(id: number) {
    return this.get<Ordine>(`/ordini/${id}`);
  }
  proposta(articoloId: number, fornitoreId: number) {
    return this.get<PropostaRiga>('/ordini/riga', {
      articoloId: String(articoloId),
      fornitoreId: String(fornitoreId),
    });
  }
  crea(x: OrdineInput) {
    return this.post<Ordine>('/ordini', x);
  }
  daFabbisogno(fornitoreId: number, righe: { articoloId: number; quantita: number }[]) {
    return this.post<Ordine>('/ordini/da-fabbisogno', { fornitoreId, righe });
  }
  salva(id: number, x: OrdineInput) {
    return firstValueFrom(this.http.put<Ordine>(this.url(`/ordini/${id}`), x));
  }
  elimina(id: number) {
    return firstValueFrom(this.http.delete<void>(this.url(`/ordini/${id}`)));
  }
  invia(id: number, xmin: number) {
    return this.post<Ordine>(`/ordini/${id}/invia`, { xmin });
  }
  chiudi(id: number) {
    return this.post<Ordine>(`/ordini/${id}/chiudi`);
  }
  annulla(id: number) {
    return this.post<Ordine>(`/ordini/${id}/annulla`);
  }
  arrivo(id: number, x: ArrivoInput) {
    return this.post<{ ordine: Ordine; prezziDaAggiornare: PrezzoDaAggiornare[] }>(`/ordini/${id}/arrivi`, x);
  }
  annullaArrivo(id: number) {
    return this.post<Ordine>(`/arrivi/${id}/annulla`);
  }
  /** Accetta la proposta di prezzo: il resto del rapporto col fornitore resta com'è. */
  aggiornaPrezzo(p: PrezzoDaAggiornare) {
    const url = this.azienda.url(`gestione/articoli/${p.articoloId}/fornitori/${p.fornitoreId}`);
    return firstValueFrom(
      this.http.put(url, {
        codiceFornitore: p.codiceFornitore,
        prezzo: p.prezzoNuovo,
        giorniConsegna: p.giorniConsegna,
        preferito: p.preferito,
      }),
    );
  }

  /** La bozza arriva come file; il documento inviato come indirizzo temporaneo dell'archivio. */
  async pdf(id: number): Promise<{ url: string } | { file: FileScaricato }> {
    const r = await firstValueFrom(
      this.http.get(this.url(`/ordini/${id}/pdf`), {
        observe: 'response',
        responseType: 'blob',
        context: new HttpContext().set(IGNORA_404, true),
      }),
    );
    const blob = r.body!;
    if (r.headers.get('Content-Type')?.startsWith('application/json')) {
      return { url: (JSON.parse(await blob.text()) as { url: string }).url };
    }
    const nome = nomeDaContentDisposition(r.headers.get('Content-Disposition'), 'Ordine.pdf');
    return { file: { blob, nome } };
  }
}
