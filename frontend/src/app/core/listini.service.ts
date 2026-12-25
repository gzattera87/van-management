import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import type { Pagina, QueryElenco } from './modelli';

export interface ListinoElenco {
  id: number;
  nome: string;
  descrizione: string | null;
  attivo: boolean;
  numeroPrezzi: number;
}

export interface Listino {
  id: number;
  nome: string;
  descrizione: string | null;
  attivo: boolean;
  /** Da rimandare al salvataggio: il server rifiuta se il listino è cambiato nel frattempo. */
  xmin: number;
}

export interface ListinoInput {
  nome: string;
  descrizione: string | null;
  attivo?: boolean;
  xmin?: number;
}

/** Il margine lo calcola il server, sul prezzo che vale per il listino. */
export interface PrezzoListino {
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  prezzoBase: number;
  /** Null: vale il prezzo base. */
  prezzo: number | null;
  costo: number | null;
  margine: number | null;
}

/** Listini di vendita dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class ListiniService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  /** Cresce a ogni listino creato, modificato o eliminato: chi li mostra li rilegge. */
  readonly versione = signal(0);

  private url(p = ''): string {
    return this.azienda.url(`gestione/listini${p}`);
  }

  elenco(q: QueryElenco): Promise<Pagina<ListinoElenco>> {
    return firstValueFrom(this.http.get<Pagina<ListinoElenco>>(this.url(), { params: parametriElenco(q) }));
  }
  /** Anche i disattivati: un documento o un cliente può averne uno. */
  async tutti(): Promise<ListinoElenco[]> {
    const params = { dimensione: '200', attivi: 'false', ordina: 'nome' };
    return (await firstValueFrom(this.http.get<Pagina<ListinoElenco>>(this.url(), { params }))).elementi;
  }
  /** Il listino da proporre per un cliente: il suo, se ancora attivo; altrimenti il prezzo base (null). */
  async proposto(listinoId: number | null): Promise<number | null> {
    if (listinoId === null) return null;
    return (await this.tutti()).some((l) => l.id === listinoId && l.attivo) ? listinoId : null;
  }
  listino(id: number): Promise<Listino> {
    return firstValueFrom(this.http.get<Listino>(this.url(`/${id}`)));
  }
  async salva(x: ListinoInput, id?: number): Promise<Listino> {
    const richiesta = id ? this.http.put<Listino>(this.url(`/${id}`), x) : this.http.post<Listino>(this.url(), x);
    const salvato = await firstValueFrom(richiesta);
    this.versione.update((v) => v + 1);
    return salvato;
  }
  async elimina(id: number): Promise<void> {
    await firstValueFrom(this.http.delete(this.url(`/${id}`)));
    this.versione.update((v) => v + 1);
  }

  prezzi(id: number, q: QueryElenco): Promise<Pagina<PrezzoListino>> {
    return firstValueFrom(
      this.http.get<Pagina<PrezzoListino>>(this.url(`/${id}/prezzi`), { params: parametriElenco(q) }),
    );
  }
  impostaPrezzo(id: number, articoloId: number, prezzo: number): Promise<PrezzoListino> {
    return firstValueFrom(this.http.put<PrezzoListino>(this.url(`/${id}/prezzi/${articoloId}`), { prezzo }));
  }
  async togliPrezzo(id: number, articoloId: number): Promise<void> {
    await firstValueFrom(this.http.delete(this.url(`/${id}/prezzi/${articoloId}`)));
  }
}
