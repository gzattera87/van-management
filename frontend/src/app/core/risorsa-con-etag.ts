import { HttpClient, HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { DbLocaleService, Memorizzato } from './db-locale.service';

const CHIAVE = 'ultimo';

/**
 * Risorsa dell'azienda corrente letta per l'inserimento e tenuta in cache in memoria e in IndexedDB (database
 * dell'azienda). A ogni `carica()` si rivalida con l'ETag (304 → si tiene la copia locale); senza rete si usa l'ultima copia.
 */
export abstract class RisorsaConEtag<T> {
  protected readonly http = inject(HttpClient);
  protected readonly azienda = inject(AziendaCorrenteService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly memoria = new Map<number, Memorizzato<T>>();
  protected readonly dati = signal<T | null>(null);

  /** @param store store IndexedDB della risorsa @param percorso risorsa sotto l'azienda */
  protected constructor(private readonly store: 'cataloghi' | 'clienti', private readonly percorso: string) {}

  async carica(): Promise<T> {
    const id = this.azienda.aziendaId();
    if (id === null) throw new Error('Nessuna azienda corrente');
    const locale = this.memoria.get(id) ?? (await this.leggi(id));
    if (locale && this.azienda.aziendaId() === id) this.dati.set(locale.dati);

    try {
      const headers = locale?.etag ? new HttpHeaders({ 'If-None-Match': locale.etag }) : undefined;
      const r = await firstValueFrom(this.http.get<T>(this.azienda.url(this.percorso), { headers, observe: 'response' }));
      return this.memorizza(id, { etag: r.headers.get('ETag'), dati: r.body!, aggiornatoIl: new Date().toISOString() });
    } catch (e) {
      // 304: invariato (e verificato adesso). Errore di rete: si resta sulla copia locale, se c'è.
      if (locale && e instanceof HttpErrorResponse && e.status === 304)
        return this.memorizza(id, { ...locale, aggiornatoIl: new Date().toISOString() });
      if (locale && e instanceof HttpErrorResponse && e.status === 0) return this.memorizza(id, locale);
      throw e;
    }
  }

  /** Da chiamare all'uscita (i database locali li elimina `DbLocaleService.eliminaTutto`). */
  svuota(): void {
    this.memoria.clear();
    this.dati.set(null);
  }

  /**
   * Copia locale modificata dall'app (es. dopo un inserimento): si salva subito, anche offline, senza ETag
   * così il prossimo `carica()` rilegge tutto dal server.
   */
  protected aggiornaLocale(dati: T): void {
    const id = this.azienda.aziendaId();
    if (id !== null)
      void this.memorizza(id, { etag: null, dati, aggiornatoIl: this.memoria.get(id)?.aggiornatoIl ?? new Date().toISOString() });
  }

  /**
   * Come `aggiornaLocale`, partendo dalla copia in memoria o in IndexedDB: vale anche se la risorsa non è ancora stata
   * caricata in questa sessione. Senza una copia non c'è nulla da aggiornare: il prossimo `carica()` legge tutto.
   */
  protected async modificaLocale(modifica: (dati: T) => T): Promise<void> {
    const id = this.azienda.aziendaId();
    if (id === null) return;
    const m = this.memoria.get(id) ?? (await this.leggi(id));
    if (m) await this.memorizza(id, { ...m, etag: null, dati: modifica(m.dati) });
  }

  private async memorizza(id: number, m: Memorizzato<T>): Promise<T> {
    this.memoria.set(id, m);
    if (this.azienda.aziendaId() === id) this.dati.set(m.dati);
    try {
      await (await this.dbLocale.db(id)).put(this.store, m, CHIAVE);
    } catch {
      /* storage non disponibile o pieno: basta la memoria */
    }
    return m.dati;
  }

  private async leggi(id: number): Promise<Memorizzato<T> | null> {
    try {
      return ((await (await this.dbLocale.db(id)).get(this.store, CHIAVE)) as Memorizzato<T> | undefined) ?? null;
    } catch {
      return null;
    }
  }
}
