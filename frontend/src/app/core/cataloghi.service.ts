import { HttpClient, HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { Cataloghi } from './modelli';

interface Memorizzato { etag: string | null; dati: Cataloghi }
const chiave = (aziendaId: number) => `cataloghi:${aziendaId}`;

/**
 * Cataloghi per l'inserimento (attività, attrezzature, mezzi, passo delle durate), senza prezzi.
 * Cache in memoria e in localStorage per azienda; a ogni `carica()` si rivalida con l'ETag
 * (304 → si tiene la copia locale). Senza rete si usa l'ultima copia disponibile.
 */
@Injectable({ providedIn: 'root' })
export class CataloghiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly memoria = new Map<number, Memorizzato>();
  readonly cataloghi = signal<Cataloghi | null>(null);

  async carica(): Promise<Cataloghi> {
    const id = this.azienda.aziendaId();
    if (id === null) throw new Error('Nessuna azienda corrente');
    const locale = this.memoria.get(id) ?? this.leggi(id);
    if (locale) this.cataloghi.set(locale.dati);

    try {
      const headers = locale?.etag ? new HttpHeaders({ 'If-None-Match': locale.etag }) : undefined;
      const r = await firstValueFrom(this.http.get<Cataloghi>(this.azienda.url('cataloghi'), { headers, observe: 'response' }));
      return this.memorizza(id, { etag: r.headers.get('ETag'), dati: r.body! });
    } catch (e) {
      // 304: invariato. Errore di rete: si resta sulla copia locale, se c'è.
      if (locale && e instanceof HttpErrorResponse && (e.status === 304 || e.status === 0)) return this.memorizza(id, locale);
      throw e;
    }
  }

  /** Da chiamare all'uscita: i cataloghi restano per azienda e non devono passare a un altro account. */
  svuota(): void {
    this.memoria.clear();
    this.cataloghi.set(null);
    Object.keys(localStorage).filter((k) => k.startsWith('cataloghi:')).forEach((k) => localStorage.removeItem(k));
  }

  private memorizza(id: number, m: Memorizzato): Cataloghi {
    this.memoria.set(id, m);
    if (this.azienda.aziendaId() === id) this.cataloghi.set(m.dati);
    try { localStorage.setItem(chiave(id), JSON.stringify(m)); } catch { /* quota piena: basta la memoria */ }
    return m.dati;
  }

  private leggi(id: number): Memorizzato | null {
    try {
      const v = localStorage.getItem(chiave(id));
      return v ? (JSON.parse(v) as Memorizzato) : null;
    } catch {
      return null;
    }
  }
}
