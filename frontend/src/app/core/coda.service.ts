import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { ToastController } from '@ionic/angular';
import { firstValueFrom } from 'rxjs';

import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { ConnessioneService } from './connessione.service';
import {
  DbLocaleService,
  type CaricoMovimento,
  type ElementoCoda,
  type TipoElementoCoda,
  type TipoMovimentoCoda,
} from './db-locale.service';
import { messaggioErroreApi } from './errori';
import type { OreInput } from './ore.service';
import { SessioneService } from './sessione.service';

/** Attese prima di riprovare dopo il 1°, 2°, 3° e (dal 4° in poi) ogni altro tentativo fallito per rete o server. */
export const ATTESE_MS = [5_000, 30_000, 120_000, 600_000];

/** Attesa prima del prossimo invio dopo `tentativi` tentativi falliti. */
export const attesa = (tentativi: number) => ATTESE_MS[Math.min(Math.max(tentativi, 1), ATTESE_MS.length) - 1];

/** Rotta di ogni tipo di elemento, sotto `/aziende/{id}/`. */
export const ROTTE_CODA: Record<TipoElementoCoda, (e: ElementoCoda) => string> = {
  ore: () => 'ore',
  prelievi: (e) => `commesse/${e.carico.commessaId}/prelievi`,
  resi: (e) => `commesse/${e.carico.commessaId}/resi`,
};

/**
 * Rifiuto del server per l'elemento stesso (4xx): resta "Da correggere". Non lo sono 401 (sessione da rinnovare),
 * 408 e 429 (riprovare più tardi), né gli errori di rete e del server (5xx).
 */
export function rifiutato(e: unknown): e is HttpErrorResponse {
  return e instanceof HttpErrorResponse && e.status >= 400 && e.status < 500 && ![401, 408, 429].includes(e.status);
}

/** Elemento in coda con l'azienda in cui è stato creato. */
export type ElementoCodaAzienda = ElementoCoda & { aziendaId: number };

export type OreInCoda = Extract<ElementoCodaAzienda, { tipo: 'ore' }>;
export type MovimentoInCoda = Extract<ElementoCodaAzienda, { tipo: TipoMovimentoCoda }>;
export const oreInCoda = (e: ElementoCodaAzienda): e is OreInCoda => e.tipo === 'ore';
export const movimentoInCoda = (e: ElementoCodaAzienda): e is MovimentoInCoda => e.tipo !== 'ore';

/**
 * Coda delle registrazioni create senza rete, nel database locale dell'azienda in cui sono state create. Si invia in
 * ordine di inserimento, una alla volta, sempre alla rotta dell'azienda d'origine: un errore di rete o del server ferma
 * l'invio e lo ripete con attesa crescente; un rifiuto (4xx) lascia l'elemento "Da correggere" e si prosegue con gli altri.
 * Nessun Background Sync: si invia ad app aperta (al ritorno della rete, all'avvio e con "Invia ora").
 */
@Injectable({ providedIn: 'root' })
export class CodaService {
  private readonly http = inject(HttpClient);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly sessione = inject(SessioneService);
  private readonly connessione = inject(ConnessioneService);
  private readonly toast = inject(ToastController);

  private readonly _elementi = signal<ElementoCodaAzienda[]>([]);
  private readonly _totale = signal(0);
  private readonly _inviati = signal(0);
  private inCorso: Promise<number> | null = null;
  private timer?: ReturnType<typeof setTimeout>;

  /** Elementi in coda nell'azienda corrente, in ordine di inserimento. */
  readonly elementi = this._elementi.asReadonly();
  /** Elementi in coda in tutte le aziende del dispositivo. */
  readonly totale = this._totale.asReadonly();
  /** Cresce a ogni elemento accettato dal server: le pagine rileggono i dati. */
  readonly inviati = this._inviati.asReadonly();

  /** Mette in coda una registrazione di ore dell'azienda corrente; `chiave` = quella del tentativo online fallito. */
  accodaOre(carico: OreInput): Promise<ElementoCoda> {
    return this.accoda({ ...this.nuovo(carico.chiaveClient), tipo: 'ore', carico });
  }

  /** Mette in coda un prelievo o un reso; `chiave` = quella della riga già tentata online. */
  accodaMovimento(tipo: TipoMovimentoCoda, chiave: string, carico: CaricoMovimento): Promise<ElementoCoda> {
    return this.accoda({ ...this.nuovo(chiave), tipo, carico });
  }

  private nuovo(chiave: string) {
    return { chiave, stato: 'DaInviare' as const, errore: null, tentativi: 0, creatoIl: new Date().toISOString() };
  }

  private async accoda(e: ElementoCoda): Promise<ElementoCoda> {
    const aziendaId = this.aziendaCorrente();
    await (await this.dbLocale.db(aziendaId)).put('coda', e);
    await this.ricarica();
    void this.invia();
    return e;
  }

  /** Toglie l'elemento dalla coda senza inviarlo. */
  async scarta(chiave: string): Promise<void> {
    const db = await this.dbLocale.db(this.aziendaCorrente());
    const e = await db.get('coda', chiave);
    if (e?.stato === 'InInvio' && this.inCorso) throw new Error('Invio in corso: riprova tra qualche secondo');
    await db.delete('coda', chiave);
    await this.ricarica();
  }

  /** Rinvia un elemento "Da correggere" così com'è (per esempio dopo che l'amministratore ha riaperto il mese). */
  async rinvia(chiave: string): Promise<number> {
    const db = await this.dbLocale.db(this.aziendaCorrente());
    const e = await db.get('coda', chiave);
    if (e) await db.put('coda', { ...e, stato: 'DaInviare', errore: null, tentativi: 0 });
    await this.ricarica();
    return this.inviaOra();
  }

  /** "Invia ora": verifica la rete e invia subito, senza aspettare l'attesa in corso. */
  async inviaOra(): Promise<number> {
    if (!this.connessione.online()) await this.connessione.verifica();
    return this.invia();
  }

  /** Invia la coda di tutte le aziende; un solo invio alla volta. Restituisce gli elementi accettati. */
  invia(): Promise<number> {
    this.inCorso ??= this.eseguiInvio().finally(() => (this.inCorso = null));
    return this.inCorso;
  }

  /** Elementi in coda in tutte le aziende (per la conferma dell'uscita). */
  async contaTutti(): Promise<number> {
    let n = 0;
    for (const id of await this.aziende()) {
      try {
        n += await (await this.dbLocale.db(id)).count('coda');
      } catch {
        /* database non disponibile */
      }
    }
    return n;
  }

  /** Rilegge la coda dell'azienda corrente e il totale (all'avvio e dopo un cambio di azienda). */
  async ricarica(): Promise<void> {
    const corrente = this.azienda.aziendaId();
    let elementi: ElementoCodaAzienda[] = [];
    if (corrente !== null) {
      try {
        elementi = (await (await this.dbLocale.db(corrente)).getAllFromIndex('coda', 'creatoIl')).map((e) => ({
          ...e,
          aziendaId: corrente,
        }));
      } catch {
        /* database non disponibile */
      }
    }
    if (this.azienda.aziendaId() === corrente) this._elementi.set(elementi);
    this._totale.set(await this.contaTutti());
  }

  /** Da chiamare all'uscita: la coda (eliminata con i database locali) non deve restare in memoria. */
  svuota(): void {
    clearTimeout(this.timer);
    this._elementi.set([]);
    this._totale.set(0);
  }

  private async eseguiInvio(): Promise<number> {
    clearTimeout(this.timer);
    let inviati = 0;
    const avvisi = new Set<string>();
    if (this.connessione.online()) {
      esterno: for (const aziendaId of await this.aziende()) {
        const db = await this.dbLocale.db(aziendaId);
        for (const { chiave } of await db.getAllFromIndex('coda', 'creatoIl')) {
          // Si rilegge l'elemento: può essere stato scartato nel frattempo.
          const e = await db.get('coda', chiave);
          if (!e || e.stato === 'DaCorreggere') continue;
          await db.put('coda', { ...e, stato: 'InInvio' });
          try {
            // 201 la prima volta, 200 se il server l'aveva già: per l'app è lo stesso esito.
            const risposta = await firstValueFrom(
              this.http.post<{ avvisi?: string[] } | null>(
                `${environment.apiBase}/api/v1/aziende/${aziendaId}/${ROTTE_CODA[e.tipo](e)}`,
                e.carico,
              ),
            );
            // Gli avvisi di un prelievo (giacenza negativa) arrivano solo adesso: si mostrano.
            if (e.tipo !== 'ore') for (const a of risposta?.avvisi ?? []) avvisi.add(a);
            await db.delete('coda', chiave);
            inviati++;
          } catch (err) {
            if (rifiutato(err)) {
              await db.put('coda', { ...e, stato: 'DaCorreggere', errore: messaggioErroreApi(err) });
              continue;
            }
            // Rete o server: si ferma tutto (l'ordine resta quello di inserimento) e si riprova più tardi.
            const tentativi = e.tentativi + 1;
            await db.put('coda', { ...e, stato: 'DaInviare', tentativi });
            this.timer = setTimeout(() => void this.invia(), attesa(tentativi));
            break esterno;
          }
        }
      }
    }
    await this.ricarica();
    if (inviati) {
      this._inviati.update((n) => n + inviati);
      const t = await this.toast.create({
        message: inviati === 1 ? '1 registrazione inviata' : `${inviati} registrazioni inviate`,
        duration: 3000,
        color: 'success',
        position: 'top',
      });
      await t.present();
    }
    for (const message of avvisi) {
      const t = await this.toast.create({ message, duration: 5000, color: 'warning', position: 'top' });
      await t.present();
    }
    return inviati;
  }

  /** Aziende di cui inviare la coda: quelle del profilo e quelle con un database sul dispositivo. */
  private async aziende(): Promise<number[]> {
    const note = (this.sessione.me()?.aziende ?? []).map((a) => a.id);
    return [...new Set([...note, ...(await this.dbLocale.aziende())])].sort((a, b) => a - b);
  }

  private aziendaCorrente(): number {
    const id = this.azienda.aziendaId();
    if (id === null) throw new Error('Nessuna azienda corrente');
    return id;
  }
}
