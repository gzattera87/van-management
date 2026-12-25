import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import type {
  AggiornamentoListino,
  AliquotaInput,
  AliquotaIva,
  Articolo,
  ArticoloInput,
  ArticoloSimile,
  CategoriaArticolo,
  CategoriaInput,
  LavorazioneInput,
  Pagina,
  QueryElenco,
  RichiestaListino,
  TipoLavorazione,
  UnitaMisura,
} from './modelli';

/** Quanto basta per i campi di scelta (il massimo del server). */
const TUTTI = { dimensione: '200', attivi: 'false' };

/** Le categorie in ordine ad albero, con il nome completo "Superiore / Nome". */
export function alberoCategorie(categorie: CategoriaArticolo[]): (CategoriaArticolo & { etichetta: string })[] {
  return categorie
    .filter((c) => c.categoriaPadreId === null)
    .flatMap((p) => [
      { ...p, etichetta: p.nome },
      ...categorie
        .filter((f) => f.categoriaPadreId === p.id)
        .map((f) => ({ ...f, etichetta: `${p.nome} / ${f.nome}` })),
    ]);
}

/** Articoli, categorie, aliquote IVA e tipi di lavorazione dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class ArticoliService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private get<T>(p: string, params?: Record<string, string>) {
    return firstValueFrom(this.http.get<T>(this.azienda.url(p), { params }));
  }
  private post<T>(p: string, corpo: unknown) {
    return firstValueFrom(this.http.post<T>(this.azienda.url(p), corpo));
  }
  private put<T>(p: string, corpo: unknown) {
    return firstValueFrom(this.http.put<T>(this.azienda.url(p), corpo));
  }
  /** `true` se l'elemento era in uso ed è stato solo disattivato. */
  private async delete(p: string): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.azienda.url(p)));
    return r?.disattivato === true;
  }

  articoli(q: QueryElenco) {
    return this.get<Pagina<Articolo>>('gestione/articoli', parametriElenco(q));
  }
  articolo(id: number) {
    return this.get<Articolo>(`gestione/articoli/${id}`);
  }
  salvaArticolo(x: ArticoloInput, id?: number) {
    return id ? this.put<Articolo>(`gestione/articoli/${id}`, x) : this.post<Articolo>('gestione/articoli', x);
  }
  simili(descrizione: string): Promise<ArticoloSimile[]> {
    return this.get<ArticoloSimile[]>('gestione/articoli/simili', { descrizione });
  }
  eliminaArticolo(id: number) {
    return this.delete(`gestione/articoli/${id}`);
  }
  aggiornaListino(r: RichiestaListino) {
    return this.post<AggiornamentoListino>('gestione/articoli/aggiorna-listino', r);
  }

  categorie(anchedisattivate = false) {
    return this.get<CategoriaArticolo[]>('gestione/categorie-articolo', { attivi: String(!anchedisattivate) });
  }
  salvaCategoria(x: CategoriaInput, id?: number) {
    return id
      ? this.put<CategoriaArticolo>(`gestione/categorie-articolo/${id}`, x)
      : this.post<CategoriaArticolo>('gestione/categorie-articolo', x);
  }
  eliminaCategoria(id: number) {
    return this.delete(`gestione/categorie-articolo/${id}`);
  }

  /** Tutte le unità, anche disattivate: il campo di scelta mostra le attive e quella già usata. */
  async tutteLeUnita() {
    return (await this.get<Pagina<UnitaMisura>>('gestione/unita-misura', TUTTI)).elementi;
  }
  async tutteLeAliquote() {
    return (await this.get<Pagina<AliquotaIva>>('gestione/aliquote-iva', TUTTI)).elementi;
  }

  aliquote(q: QueryElenco) {
    return this.get<Pagina<AliquotaIva>>('gestione/aliquote-iva', parametriElenco(q));
  }
  aliquota(id: number) {
    return this.get<AliquotaIva>(`gestione/aliquote-iva/${id}`);
  }
  salvaAliquota(x: AliquotaInput, id?: number) {
    return id ? this.put<AliquotaIva>(`admin/aliquote-iva/${id}`, x) : this.post<AliquotaIva>('admin/aliquote-iva', x);
  }
  eliminaAliquota(id: number) {
    return this.delete(`admin/aliquote-iva/${id}`);
  }

  lavorazioni(q: QueryElenco) {
    return this.get<Pagina<TipoLavorazione>>('gestione/tipi-lavorazione', parametriElenco(q));
  }
  lavorazione(id: number) {
    return this.get<TipoLavorazione>(`gestione/tipi-lavorazione/${id}`);
  }
  salvaLavorazione(x: LavorazioneInput, id?: number) {
    return id
      ? this.put<TipoLavorazione>(`admin/tipi-lavorazione/${id}`, x)
      : this.post<TipoLavorazione>('admin/tipi-lavorazione', x);
  }
  eliminaLavorazione(id: number) {
    return this.delete(`admin/tipi-lavorazione/${id}`);
  }
}
