import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { ToastController } from '@ionic/angular';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { ConnessioneService } from './connessione.service';
import { DbLocaleService, ElementoCoda } from './db-locale.service';
import { messaggioErroreApi } from './errori';
import { Cataloghi, ClienteOperatore, Intervento, InterventoInput } from './modelli';
import { SessioneService } from './sessione.service';

/** Attese prima di riprovare dopo il 1°, 2°, 3° e (dal 4° in poi) ogni altro tentativo fallito per rete o server. */
export const ATTESE_MS = [5_000, 30_000, 120_000, 600_000];

/** Attesa prima del prossimo invio dopo `tentativi` tentativi falliti. */
export const attesa = (tentativi: number) => ATTESE_MS[Math.min(Math.max(tentativi, 1), ATTESE_MS.length) - 1];

/**
 * Rifiuto del server per l'intervento stesso (4xx): resta "Da correggere". Non lo sono 401 (sessione da rinnovare),
 * 408 e 429 (riprovare più tardi), né gli errori di rete e del server (5xx).
 */
export function rifiutato(e: unknown): e is HttpErrorResponse {
  return e instanceof HttpErrorResponse && e.status >= 400 && e.status < 500 && ![401, 408, 429].includes(e.status);
}

/** Elemento in coda con l'azienda in cui è stato creato. */
export type ElementoCodaAzienda = ElementoCoda & { aziendaId: number };

/**
 * Intervento in coda come card della scheda Oggi: nomi di cliente, attività, attrezzature e mezzo presi dalle copie
 * locali di clienti e cataloghi (id negativo: non è un intervento del server).
 */
export function vistaElemento(e: ElementoCoda, cataloghi: Cataloghi | null, clienti: ClienteOperatore[] | null): Intervento {
  const p = e.payload;
  const cliente = clienti?.find((c) => c.id === p.clienteId);
  const indirizzo = cliente?.indirizzi.find((i) => i.id === p.indirizzoClienteId);
  return {
    id: -1, data: p.data, clienteId: p.clienteId, clienteNome: cliente?.nome ?? 'Cliente', indirizzoClienteId: p.indirizzoClienteId,
    indirizzo: indirizzo?.indirizzoCompleto ?? '', indirizzoEtichetta: indirizzo?.etichetta ?? null, mezzoId: p.mezzoId,
    mezzoNome: p.mezzoId === null ? null : cataloghi?.mezzi.find((m) => m.id === p.mezzoId)?.nome ?? 'Mezzo',
    kmManuali: p.kmManuali, note: p.note, minutiTotali: p.attivita.reduce((s, r) => s + r.minuti, 0),
    attivita: p.attivita.map((r) => ({ ...r, nome: cataloghi?.attivita.find((a) => a.id === r.tipoAttivitaId)?.nome ?? 'Attività' })),
    attrezzature: p.attrezzature.map((u) => {
      const a = cataloghi?.attrezzature.find((x) => x.id === u.attrezzaturaId);
      return { ...u, nome: a?.nome ?? 'Attrezzatura', unitaMisura: a?.unitaMisura ?? '' };
    }),
    avvisi: [], colleghiIds: p.colleghiIds,
  };
}

/**
 * Coda degli interventi creati senza rete, nel database locale dell'azienda in cui sono stati creati. Si invia in ordine
 * di inserimento, un intervento alla volta, sempre alla rotta dell'azienda d'origine: un errore di rete o del server
 * ferma l'invio e lo ripete con attesa crescente; un rifiuto (4xx) lascia l'intervento "Da correggere" e si prosegue.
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

  /** Interventi in coda nell'azienda corrente, in ordine di inserimento. */
  readonly elementi = this._elementi.asReadonly();
  /** Interventi in coda in tutte le aziende del dispositivo. */
  readonly totale = this._totale.asReadonly();
  /** Cresce a ogni intervento accettato dal server: le pagine rileggono i dati. */
  readonly inviati = this._inviati.asReadonly();

  /** Mette in coda un nuovo intervento dell'azienda corrente; `chiave` = quella del tentativo online fallito, se c'è stato. */
  async accoda(payload: InterventoInput, chiave: string = crypto.randomUUID()): Promise<ElementoCoda> {
    const aziendaId = this.aziendaCorrente();
    const e: ElementoCoda = {
      chiave, payload: { ...payload, chiaveClient: chiave }, stato: 'DaInviare', errore: null, tentativi: 0,
      creatoIl: new Date().toISOString(),
    };
    await (await this.dbLocale.db(aziendaId)).put('coda', e);
    await this.ricarica();
    void this.invia();
    return e;
  }

  /** Elemento in coda dell'azienda corrente. */
  async leggi(chiave: string): Promise<ElementoCoda | undefined> {
    return (await this.dbLocale.db(this.aziendaCorrente())).get('coda', chiave);
  }

  /** Modifica solo sul dispositivo; l'intervento torna "Da inviare" (anche se era da correggere). */
  async modifica(chiave: string, payload: InterventoInput): Promise<void> {
    const db = await this.dbLocale.db(this.aziendaCorrente());
    const e = await db.get('coda', chiave);
    if (!e) throw new Error('Intervento non più in coda: potrebbe essere già stato inviato');
    if (e.stato === 'InInvio' && this.inCorso) throw new Error('Invio in corso: riprova tra qualche secondo');
    await db.put('coda', { ...e, payload: { ...payload, chiaveClient: chiave }, stato: 'DaInviare', errore: null, tentativi: 0 });
    await this.ricarica();
    void this.invia();
  }

  /** Toglie l'intervento dalla coda senza inviarlo. */
  async scarta(chiave: string): Promise<void> {
    const db = await this.dbLocale.db(this.aziendaCorrente());
    const e = await db.get('coda', chiave);
    if (e?.stato === 'InInvio' && this.inCorso) throw new Error('Invio in corso: riprova tra qualche secondo');
    await db.delete('coda', chiave);
    await this.ricarica();
  }

  /** Rinvia un intervento "Da correggere" così com'è (es. dopo che l'amministratore ha riaperto il mese). */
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

  /** Invia la coda di tutte le aziende; un solo invio alla volta. Restituisce gli interventi accettati. */
  invia(): Promise<number> {
    this.inCorso ??= this.eseguiInvio().finally(() => (this.inCorso = null));
    return this.inCorso;
  }

  /** Interventi in coda in tutte le aziende (per la conferma dell'uscita). */
  async contaTutti(): Promise<number> {
    let n = 0;
    for (const id of await this.aziende()) {
      try { n += await (await this.dbLocale.db(id)).count('coda'); } catch { /* database non disponibile */ }
    }
    return n;
  }

  /** Rilegge la coda dell'azienda corrente e il totale (all'avvio e dopo un cambio di azienda). */
  async ricarica(): Promise<void> {
    const corrente = this.azienda.aziendaId();
    let elementi: ElementoCodaAzienda[] = [];
    if (corrente !== null) {
      try {
        elementi = (await (await this.dbLocale.db(corrente)).getAllFromIndex('coda', 'creatoIl')).map((e) => ({ ...e, aziendaId: corrente }));
      } catch { /* database non disponibile */ }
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
    if (this.connessione.online()) {
      esterno: for (const aziendaId of await this.aziende()) {
        const db = await this.dbLocale.db(aziendaId);
        for (const { chiave } of await db.getAllFromIndex('coda', 'creatoIl')) {
          // Si rilegge l'elemento: può essere stato modificato o scartato nel frattempo.
          const e = await db.get('coda', chiave);
          if (!e || e.stato === 'DaCorreggere') continue;
          await db.put('coda', { ...e, stato: 'InInvio' });
          try {
            await firstValueFrom(this.http.post<Intervento>(`${environment.apiBase}/api/v1/aziende/${aziendaId}/interventi`, e.payload));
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
        message: inviati === 1 ? '1 intervento inviato' : `${inviati} interventi inviati`, duration: 3000, color: 'success', position: 'top',
      });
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
