import { HttpClient, HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';

interface Memorizzato<T> { etag: string | null; dati: T }

/**
 * Risorsa dell'azienda corrente letta per l'inserimento e tenuta in cache in memoria e in localStorage, per azienda.
 * A ogni `carica()` si rivalida con l'ETag (304 → si tiene la copia locale); senza rete si usa l'ultima copia.
 */
export abstract class RisorsaConEtag<T> {
  protected readonly http = inject(HttpClient);
  protected readonly azienda = inject(AziendaCorrenteService);
  private readonly memoria = new Map<number, Memorizzato<T>>();
  protected readonly dati = signal<T | null>(null);

  /** @param prefisso chiave in localStorage (`<prefisso>:<aziendaId>`) @param percorso risorsa sotto l'azienda */
  protected constructor(private readonly prefisso: string, private readonly percorso: string) {}

  async carica(): Promise<T> {
    const id = this.azienda.aziendaId();
    if (id === null) throw new Error('Nessuna azienda corrente');
    const locale = this.memoria.get(id) ?? this.leggi(id);
    if (locale) this.dati.set(locale.dati);

    try {
      const headers = locale?.etag ? new HttpHeaders({ 'If-None-Match': locale.etag }) : undefined;
      const r = await firstValueFrom(this.http.get<T>(this.azienda.url(this.percorso), { headers, observe: 'response' }));
      return this.memorizza(id, { etag: r.headers.get('ETag'), dati: r.body! });
    } catch (e) {
      // 304: invariato. Errore di rete: si resta sulla copia locale, se c'è.
      if (locale && e instanceof HttpErrorResponse && (e.status === 304 || e.status === 0)) return this.memorizza(id, locale);
      throw e;
    }
  }

  /** Da chiamare all'uscita: i dati restano per azienda e non devono passare a un altro account. */
  svuota(): void {
    this.memoria.clear();
    this.dati.set(null);
    Object.keys(localStorage).filter((k) => k.startsWith(`${this.prefisso}:`)).forEach((k) => localStorage.removeItem(k));
  }

  /**
   * Copia locale modificata dall'app (es. dopo un inserimento): si salva subito, anche offline, senza ETag
   * così il prossimo `carica()` rilegge tutto dal server.
   */
  protected aggiornaLocale(dati: T): void {
    const id = this.azienda.aziendaId();
    if (id !== null) this.memorizza(id, { etag: null, dati });
  }

  private memorizza(id: number, m: Memorizzato<T>): T {
    this.memoria.set(id, m);
    if (this.azienda.aziendaId() === id) this.dati.set(m.dati);
    try { localStorage.setItem(`${this.prefisso}:${id}`, JSON.stringify(m)); } catch { /* quota piena: basta la memoria */ }
    return m.dati;
  }

  private leggi(id: number): Memorizzato<T> | null {
    try {
      const v = localStorage.getItem(`${this.prefisso}:${id}`);
      return v ? (JSON.parse(v) as Memorizzato<T>) : null;
    } catch {
      return null;
    }
  }
}
