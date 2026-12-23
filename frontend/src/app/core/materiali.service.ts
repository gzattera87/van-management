import { HttpClient, HttpContext, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { CodaService, rifiutato } from './coda.service';
import type { Lavoro, LavoroDettaglio } from './commesse.service';
import { DbLocaleService, type TipoMovimentoCoda } from './db-locale.service';
import { IGNORA_404 } from './errori';

/** Materiale di una commessa: nessun costo. `giacenza` null = non gestito a magazzino, non si preleva. */
export interface Materiale {
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  previsto: number;
  prelevato: number;
  giacenza: number | null;
  gestito: boolean;
  extra: boolean;
}

export interface ArticoloCercato {
  id: number;
  codice: string;
  descrizione: string;
  unita: string;
  giacenza: number;
}

export interface EsitoMovimento {
  /** True: senza rete, la registrazione è in coda. */
  accodato: boolean;
  materiali: Materiale[] | null;
  avvisi: string[];
}

/** Quanti lavori in lavorazione si scaricano in anticipo per prelevare senza rete. */
const LAVORI_IN_COPIA = 20;

/** Come il server: codice, descrizione o parte di essi, senza distinguere maiuscole e accenti. */
export function filtraArticoli(articoli: ArticoloCercato[], testo: string, massimo = 20): ArticoloCercato[] {
  const piatto = (s: string) =>
    s
      .normalize('NFD')
      .replace(/\p{Diacritic}/gu, '')
      .toLowerCase();
  const q = piatto(testo.trim());
  if (!q) return [];
  return articoli.filter((a) => piatto(a.codice).includes(q) || piatto(a.descrizione).includes(q)).slice(0, massimo);
}

/**
 * Materiali delle commesse per l'area Officina e la scheda commessa. Ciò che si legge resta sul dispositivo; senza rete
 * si legge la copia e prelievi e resi vanno in coda.
 */
@Injectable({ providedIn: 'root' })
export class MaterialiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly coda = inject(CodaService);

  /** `inSottofondo`: un 404 (commessa chiusa nel frattempo) non deve ricaricare i permessi e cambiare pagina. */
  private get<T>(p: string, params?: Record<string, string>, inSottofondo = false): Promise<T> {
    const context = new HttpContext().set(IGNORA_404, inSottofondo);
    return firstValueFrom(this.http.get<T>(this.azienda.url(p), { params, context }));
  }

  /** Dal server, aggiornando la copia; se la rete o il server non rispondono, la copia. */
  private async conCopia<T>(chiave: string, leggi: () => Promise<T>): Promise<T> {
    const aziendaId = this.azienda.aziendaId();
    try {
      const x = await leggi();
      if (aziendaId !== null) await this.salva(aziendaId, chiave, x);
      return x;
    } catch (e) {
      if (rifiutato(e) || aziendaId === null) throw e;
      const copia = await this.leggiCopia<T>(aziendaId, chiave);
      if (copia === undefined) throw e;
      return copia;
    }
  }

  private async salva(aziendaId: number, chiave: string, x: unknown): Promise<void> {
    try {
      await (await this.dbLocale.db(aziendaId)).put('officina', x, chiave);
    } catch {
      /* storage non disponibile */
    }
  }

  private async leggiCopia<T>(aziendaId: number, chiave: string): Promise<T | undefined> {
    try {
      return (await (await this.dbLocale.db(aziendaId)).get('officina', chiave)) as T | undefined;
    } catch {
      return undefined;
    }
  }

  lavori(inSottofondo = false): Promise<Lavoro[]> {
    return this.conCopia('lavori', () => this.get<Lavoro[]>('commesse', undefined, inSottofondo));
  }
  lavoro(id: number, inSottofondo = false): Promise<LavoroDettaglio> {
    return this.conCopia(`lavoro:${id}`, () => this.get<LavoroDettaglio>(`commesse/${id}`, undefined, inSottofondo));
  }
  materiali(commessaId: number, inSottofondo = false): Promise<Materiale[]> {
    return this.conCopia(`materiali:${commessaId}`, () =>
      this.get<Materiale[]>(`commesse/${commessaId}/materiali`, undefined, inSottofondo),
    );
  }

  /** Ricerca per il materiale extra: sul server, senza rete nella copia di tutti gli articoli. */
  async cerca(testo: string): Promise<ArticoloCercato[]> {
    try {
      return await this.get<ArticoloCercato[]>('articoli/cerca', { q: testo });
    } catch (e) {
      const aziendaId = this.azienda.aziendaId();
      if (rifiutato(e) || aziendaId === null) throw e;
      return filtraArticoli((await this.leggiCopia<ArticoloCercato[]>(aziendaId, 'articoli')) ?? [], testo);
    }
  }

  /** Scarica quello che serve per prelevare senza rete. Un errore lascia la copia precedente. */
  async scarica(): Promise<void> {
    try {
      const lavori = await this.lavori(true);
      await this.conCopia('articoli', () => this.get<ArticoloCercato[]>('articoli/cerca', { tutti: 'true' }, true));
      for (const l of lavori.filter((x) => x.stato === 'InLavorazione').slice(0, LAVORI_IN_COPIA)) {
        await this.lavoro(l.id, true);
        await this.materiali(l.id, true);
      }
    } catch {
      /* offline o errore del server */
    }
  }

  /**
   * Preleva o restituisce un articolo. La chiave nasce qui: se la risposta va persa e si riprova, dalla coda, il server
   * non registra due volte.
   */
  async muovi(
    tipo: TipoMovimentoCoda,
    commessaId: number,
    articoloId: number,
    quantita: number,
    descrizione: string,
  ): Promise<EsitoMovimento> {
    const chiaveClient = crypto.randomUUID();
    const righe = [{ articoloId, quantita, chiaveClient }];
    try {
      const r = await firstValueFrom(
        this.http.post<{ materiali: Materiale[]; avvisi: string[] }>(
          this.azienda.url(`commesse/${commessaId}/${tipo}`),
          { righe },
        ),
      );
      await this.salva(this.azienda.aziendaId()!, `materiali:${commessaId}`, r.materiali);
      return { accodato: false, materiali: r.materiali, avvisi: r.avvisi };
    } catch (e) {
      if (!(e instanceof HttpErrorResponse) || rifiutato(e)) throw e;
      await this.coda.accodaMovimento(tipo, chiaveClient, { commessaId, descrizione, righe });
      return { accodato: true, materiali: null, avvisi: [] };
    }
  }
}
