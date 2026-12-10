import { Injectable } from '@angular/core';
import { DBSchema, IDBPDatabase, deleteDB, openDB } from 'idb';
import { AgendaVoce, Intervento, InterventoInput } from './modelli';

/** Versione dello schema locale: a ogni cambio di store o indici si aggiunge un passo in `migra`. */
export const VERSIONE_DB = 2;
const PREFISSO_DB = 'rapportini-';

export const nomeDb = (aziendaId: number) => `${PREFISSO_DB}${aziendaId}`;

/** Copia locale di una risorsa letta dal server, con l'ETag per rivalidarla e l'ora dell'ultima lettura riuscita. */
export interface Memorizzato<T> {
  etag: string | null;
  dati: T;
  /** ISO 8601. */
  aggiornatoIl: string;
}

/** I propri interventi di una giornata come li ha restituiti il server l'ultima volta. */
export interface GiornoInterventi {
  /** yyyy-MM-dd, chiave dello store. */
  data: string;
  interventi: Intervento[];
}

/** I propri lavori pianificati di una giornata come li ha restituiti il server l'ultima volta. */
export interface GiornoAgenda {
  /** yyyy-MM-dd, chiave dello store. */
  data: string;
  voci: AgendaVoce[];
  /** ISO 8601. */
  aggiornatoIl: string;
}

export type StatoCoda = 'DaInviare' | 'InInvio' | 'DaCorreggere';

/** Intervento creato sul dispositivo e non ancora accettato dal server. */
export interface ElementoCoda {
  /** UUID generato sul dispositivo: è la `chiaveClient` inviata al server (nessun doppione se si reinvia). */
  chiave: string;
  payload: InterventoInput & { chiaveClient: string };
  stato: StatoCoda;
  /** Messaggio del server per un intervento rifiutato (4xx). */
  errore: string | null;
  tentativi: number;
  /** ISO 8601: ordine di invio. */
  creatoIl: string;
}

export interface SchemaLocale extends DBSchema {
  cataloghi: { key: string; value: Memorizzato<unknown> };
  clienti: { key: string; value: Memorizzato<unknown> };
  interventi: { key: string; value: GiornoInterventi };
  coda: { key: string; value: ElementoCoda; indexes: { creatoIl: string } };
  agenda: { key: string; value: GiornoAgenda };
  /** Valori sparsi, es. `sincronizzatoIl` (ora dell'ultima sincronizzazione completa). */
  meta: { key: string; value: string };
}

export type DbLocale = IDBPDatabase<SchemaLocale>;

/** Passi di migrazione dello schema, dalla versione `vecchia` alla corrente. */
function migra(db: DbLocale, vecchia: number, aziendaId: number) {
  if (vecchia < 1) {
    db.createObjectStore('cataloghi');
    db.createObjectStore('clienti');
    db.createObjectStore('interventi', { keyPath: 'data' });
    db.createObjectStore('coda', { keyPath: 'chiave' }).createIndex('creatoIl', 'creatoIl');
    db.createObjectStore('meta');
    // Prima di IndexedDB cataloghi e clienti stavano in localStorage: lo spazio si libera.
    for (const p of ['cataloghi', 'clienti']) localStorage.removeItem(`${p}:${aziendaId}`);
  }
  if (vecchia < 2) db.createObjectStore('agenda', { keyPath: 'data' });
}

/**
 * Database IndexedDB sul dispositivo, uno per azienda (`rapportini-{aziendaId}`): chi lavora per più aziende non
 * mescola cache e code, e il cambio di azienda non tocca le code delle altre.
 */
@Injectable({ providedIn: 'root' })
export class DbLocaleService {
  private readonly aperti = new Map<number, Promise<DbLocale>>();

  db(aziendaId: number): Promise<DbLocale> {
    let p = this.aperti.get(aziendaId);
    if (!p) {
      p = openDB<SchemaLocale>(nomeDb(aziendaId), VERSIONE_DB, {
        upgrade: (db, vecchia) => migra(db, vecchia, aziendaId),
        // Un'altra scheda aggiorna lo schema o elimina il database: si chiude e alla prossima richiesta si riapre.
        blocking: () => this.chiudi(aziendaId),
        terminated: () => this.aperti.delete(aziendaId),
      });
      this.aperti.set(aziendaId, p);
      p.catch(() => this.aperti.delete(aziendaId));
    }
    return p;
  }

  /** Aziende che hanno un database su questo dispositivo (dove il browser sa elencarli). */
  async aziende(): Promise<number[]> {
    if (typeof indexedDB === 'undefined' || !indexedDB.databases) return [];
    try {
      return (await indexedDB.databases())
        .map((d) => d.name ?? '')
        .filter((n) => n.startsWith(PREFISSO_DB))
        .map((n) => Number(n.slice(PREFISSO_DB.length)))
        .filter((n) => Number.isInteger(n));
    } catch {
      return [];
    }
  }

  /** All'uscita: cache e code di tutte le aziende (`note` = aziende note da /me, se il browser non sa elencarle). */
  async eliminaTutto(note: number[] = []): Promise<void> {
    const ids = new Set([...note, ...this.aperti.keys(), ...(await this.aziende())]);
    for (const id of ids) {
      await this.chiudi(id);
      await deleteDB(nomeDb(id)).catch(() => undefined);
    }
  }

  private async chiudi(aziendaId: number) {
    const p = this.aperti.get(aziendaId);
    this.aperti.delete(aziendaId);
    if (p) (await p.catch(() => null))?.close();
  }
}
