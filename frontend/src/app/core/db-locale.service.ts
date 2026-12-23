import { Injectable } from '@angular/core';
import { DBSchema, IDBPDatabase, deleteDB, openDB } from 'idb';

import type { ElencoPerOre, OreInput, OreRegistrata } from './ore.service';

/** Versione dello schema locale: a ogni cambio di store o indici si aggiunge un passo in `migra`. */
export const VERSIONE_DB = 2;
const PREFISSO_DB = 'allestimenti-';

export const nomeDb = (aziendaId: number) => `${PREFISSO_DB}${aziendaId}`;

/** Il nome del tipo di movimento è anche il segmento della rotta. */
export type TipoMovimentoCoda = 'prelievi' | 'resi';
export type TipoElementoCoda = 'ore' | TipoMovimentoCoda;
export type StatoCoda = 'DaInviare' | 'InInvio' | 'DaCorreggere';

/** Prelievo o reso di un articolo su una commessa. */
export interface CaricoMovimento {
  commessaId: number;
  /** Solo per mostrare l'elemento in coda (il server la ignora). */
  descrizione: string;
  righe: { articoloId: number; quantita: number; chiaveClient: string }[];
}

interface ElementoBase {
  /** UUID generato sul dispositivo: è la `chiaveClient` inviata al server (nessun doppione se si reinvia). */
  chiave: string;
  stato: StatoCoda;
  /** Messaggio del server per un elemento rifiutato (4xx). */
  errore: string | null;
  tentativi: number;
  /** ISO 8601: ordine di invio. */
  creatoIl: string;
}

/** Registrazione creata sul dispositivo e non ancora accettata dal server: `tipo` dice a quale rotta va il `carico`. */
export type ElementoCoda = ElementoBase &
  ({ tipo: 'ore'; carico: OreInput } | { tipo: TipoMovimentoCoda; carico: CaricoMovimento });

/** Le proprie ore di una giornata come le ha restituite il server l'ultima volta. */
export interface GiornoOre {
  /** yyyy-MM-dd, chiave dello store. */
  data: string;
  righe: OreRegistrata[];
}

export interface SchemaLocale extends DBSchema {
  /** Commesse attive con le fasi: una sola voce, `elenco`. */
  commesse: { key: string; value: ElencoPerOre };
  ore: { key: string; value: GiornoOre };
  coda: { key: string; value: ElementoCoda; indexes: { creatoIl: string } };
  /** Valori sparsi, es. `sincronizzatoIl` (ora dell'ultima sincronizzazione completa). */
  meta: { key: string; value: string };
  /** Copie per lavorare senza rete: lavori, materiali delle commesse e articoli a magazzino. */
  officina: { key: string; value: unknown };
}

export type DbLocale = IDBPDatabase<SchemaLocale>;

function migra(db: DbLocale, vecchia: number) {
  if (vecchia < 1) {
    db.createObjectStore('commesse');
    db.createObjectStore('ore', { keyPath: 'data' });
    db.createObjectStore('coda', { keyPath: 'chiave' }).createIndex('creatoIl', 'creatoIl');
    db.createObjectStore('meta');
  }
  if (vecchia < 2) db.createObjectStore('officina');
}

/**
 * Database IndexedDB sul dispositivo, uno per azienda (`allestimenti-{aziendaId}`): chi lavora per più aziende non
 * mescola cache e code, e il cambio di azienda non tocca le code delle altre. L'utente è quello del dispositivo: l'uscita
 * elimina tutto.
 */
@Injectable({ providedIn: 'root' })
export class DbLocaleService {
  private readonly aperti = new Map<number, Promise<DbLocale>>();

  db(aziendaId: number): Promise<DbLocale> {
    let p = this.aperti.get(aziendaId);
    if (!p) {
      p = openDB<SchemaLocale>(nomeDb(aziendaId), VERSIONE_DB, {
        upgrade: (db, vecchia) => migra(db, vecchia),
        // Un'altra scheda aggiorna lo schema o elimina il database: si chiude e alla prossima richiesta si riapre.
        blocking: () => void this.chiudi(aziendaId),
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
