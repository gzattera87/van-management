import { Injectable, effect, inject, signal, untracked } from '@angular/core';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { CodaService } from './coda.service';
import { ConnessioneService } from './connessione.service';
import { DbLocaleService } from './db-locale.service';
import { isoData } from './formati';
import { OreService, type ElencoPerOre, type OreRegistrata } from './ore.service';

const SINCRONIZZATO_IL = 'sincronizzatoIl';
const CHIAVE_ELENCO = 'elenco';
/** Le proprie ore tenute sul dispositivo: le ultime 4 settimane. */
export const GIORNI_LOCALI = 28;

/** yyyy-MM-dd di `giorni` giorni prima di oggi. */
export function giorniFa(giorni: number, da = new Date()): string {
  const d = new Date(da);
  d.setDate(d.getDate() - giorni);
  return isoData(d);
}

/**
 * Tiene aggiornate le copie locali dell'azienda corrente (commesse con le fasi e proprie ore delle ultime 4 settimane)
 * e invia la coda: all'avvio, al ritorno della rete e al cambio di azienda. `datiDel` è l'ora dell'ultima
 * sincronizzazione completa, mostrata nella barra di stato.
 */
@Injectable({ providedIn: 'root' })
export class SincronizzazioneService {
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly connessione = inject(ConnessioneService);
  private readonly coda = inject(CodaService);
  private readonly ore = inject(OreService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly _datiDel = signal<Date | null>(null);
  private readonly avviato = signal(false);

  readonly datiDel = this._datiDel.asReadonly();

  constructor() {
    effect(() => {
      const aziendaId = this.azienda.aziendaId();
      const online = this.connessione.online();
      if (!this.avviato() || aziendaId === null) return;
      untracked(() => void this.esegui(aziendaId, online));
    });
  }

  /** Dall'area Officina: da qui in poi la sincronizzazione segue rete e azienda. */
  avvia(): void {
    this.avviato.set(true);
  }

  /** Smette di seguire rete e azienda (all'uscita). */
  ferma(): void {
    this.avviato.set(false);
    this._datiDel.set(null);
  }

  /** Commesse e passo delle durate dall'ultima sincronizzazione (null se non ancora scaricati). */
  async commesseLocali(): Promise<ElencoPerOre | null> {
    const id = this.azienda.aziendaId();
    if (id === null) return null;
    try {
      return (await (await this.dbLocale.db(id)).get('commesse', CHIAVE_ELENCO)) ?? null;
    } catch {
      return null;
    }
  }

  /** Le proprie ore dei giorni indicati dalla copia locale, in ordine di data. */
  async oreLocali(dal: string, al: string): Promise<OreRegistrata[]> {
    const id = this.azienda.aziendaId();
    if (id === null) return [];
    try {
      const giorni = await (await this.dbLocale.db(id)).getAll('ore', IDBKeyRange.bound(dal, al));
      return giorni.flatMap((g) => g.righe);
    } catch {
      return [];
    }
  }

  /** Dopo una lettura online di un intervallo: la copia locale di quei giorni diventa quella del server. */
  async salvaOre(dal: string, al: string, righe: OreRegistrata[]): Promise<void> {
    const id = this.azienda.aziendaId();
    if (id === null) return;
    try {
      const db = await this.dbLocale.db(id);
      const tx = db.transaction('ore', 'readwrite');
      await tx.store.delete(IDBKeyRange.bound(dal, al));
      const perGiorno = new Map<string, OreRegistrata[]>();
      for (const r of righe) perGiorno.set(r.data, [...(perGiorno.get(r.data) ?? []), r]);
      for (const [data, g] of perGiorno) await tx.store.put({ data, righe: g });
      await tx.done;
    } catch {
      /* storage non disponibile: resta la copia precedente */
    }
  }

  /** Rilegge dal server tutte le copie locali dell'azienda; se ci riesce, i dati sono "di adesso". */
  async aggiorna(aziendaId = this.azienda.aziendaId()): Promise<void> {
    if (aziendaId === null || aziendaId !== this.azienda.aziendaId()) return;
    const dal = giorniFa(GIORNI_LOCALI - 1);
    const al = isoData(new Date());
    try {
      const [elenco, righe] = await Promise.all([this.ore.commesse(), this.registraOre() ? this.ore.ore(dal, al) : []]);
      const db = await this.dbLocale.db(aziendaId);
      await db.put('commesse', elenco, CHIAVE_ELENCO);
      await this.salvaOre(dal, al, righe);
    } catch {
      return; // offline o errore del server: restano i dati dell'ultima sincronizzazione
    }
    const adesso = new Date();
    try {
      await (await this.dbLocale.db(aziendaId)).put('meta', adesso.toISOString(), SINCRONIZZATO_IL);
    } catch {
      /* storage non disponibile */
    }
    if (this.azienda.aziendaId() === aziendaId) this._datiDel.set(adesso);
  }

  private registraOre(): boolean {
    return this.azienda.corrente()?.registraOre ?? false;
  }

  private async esegui(aziendaId: number, online: boolean) {
    await this.coda.ricarica();
    await this.leggiData(aziendaId);
    if (!online) return;
    // Prima la coda, così le registrazioni appena inviate sono già nella copia locale.
    await this.coda.invia();
    await this.aggiorna(aziendaId);
  }

  private async leggiData(aziendaId: number) {
    let v: string | undefined;
    try {
      v = await (await this.dbLocale.db(aziendaId)).get('meta', SINCRONIZZATO_IL);
    } catch {
      /* storage non disponibile */
    }
    if (this.azienda.aziendaId() === aziendaId) this._datiDel.set(v ? new Date(v) : null);
  }
}
