import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { DbLocaleService } from './db-locale.service';
import { erroreDiRete } from './errori';
import { oggiIso, spostaGiorni } from './formati';
import {
  FiltroInterventi, Intervento, InterventoAdmin, InterventoInput, PaginaInterventi, Proposta, RiepilogoMese, RigaAttivitaInput,
  Suggerimenti,
} from './modelli';

const CHIAVE_ULTIMO_MEZZO = 'ultimoMezzo';

/** Giorni (fino a oggi compreso) i cui interventi restano sul dispositivo per la consultazione offline. */
export const GIORNI_CACHE = 28;

/** Giornate da `dal` ad `al` compresi (yyyy-MM-dd). */
function giorni(dal: string, al: string): string[] {
  const elenco: string[] = [];
  for (let d = dal; d <= al; d = spostaGiorni(d, 1)) elenco.push(d);
  return elenco;
}

/**
 * I propri interventi (schede Oggi e Storico): l'API non restituisce prezzi né importi. Le giornate delle ultime
 * 4 settimane lette dal server restano nel database locale dell'azienda e si usano quando manca la rete.
 */
@Injectable({ providedIn: 'root' })
export class InterventiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly cacheSuggerimenti = new Map<number, Promise<Suggerimenti>>();
  private url(p = '') { return this.azienda.url(`interventi${p}`); }

  /** Interventi dal giorno `dal` al giorno `al` compresi (al massimo 62 giorni); senza rete, dalla copia locale. */
  async elenco(dal: string, al = dal): Promise<Intervento[]> {
    const id = this.azienda.aziendaId()!;
    try {
      const elenco = await firstValueFrom(this.http.get<Intervento[]>(this.url(), { params: { dal, al } }));
      await this.memorizza(id, dal, al, elenco);
      return elenco;
    } catch (e) {
      const locale = erroreDiRete(e) ? await this.leggiLocale(id, dal, al) : null;
      if (!locale) throw e;
      return locale;
    }
  }

  async leggi(id: number): Promise<Intervento> {
    const azienda = this.azienda.aziendaId()!;
    try {
      return await firstValueFrom(this.http.get<Intervento>(this.url(`/${id}`)));
    } catch (e) {
      const locale = erroreDiRete(e) ? await this.cercaLocale(azienda, id) : null;
      if (!locale) throw e;
      return locale;
    }
  }

  /** Rilegge dal server le ultime 4 settimane e toglie dalla copia locale le giornate più vecchie. */
  async aggiornaCache(): Promise<void> {
    const id = this.azienda.aziendaId()!;
    const al = oggiIso();
    const dal = spostaGiorni(al, -(GIORNI_CACHE - 1));
    const elenco = await firstValueFrom(this.http.get<Intervento[]>(this.url(), { params: { dal, al } }));
    await this.memorizza(id, dal, al, elenco);
    try {
      await (await this.dbLocale.db(id)).delete('interventi', IDBKeyRange.upperBound(dal, true));
    } catch {
      /* storage non disponibile */
    }
  }

  /** Salva le giornate dell'intervallo che cadono nelle ultime 4 settimane (anche quelle vuote). */
  private async memorizza(aziendaId: number, dal: string, al: string, elenco: Intervento[]) {
    const oggi = oggiIso();
    const inizio = spostaGiorni(oggi, -(GIORNI_CACHE - 1));
    const date = giorni(dal < inizio ? inizio : dal, al > oggi ? oggi : al);
    if (!date.length) return;
    try {
      const tx = (await this.dbLocale.db(aziendaId)).transaction('interventi', 'readwrite');
      await Promise.all([...date.map((data) => tx.store.put({ data, interventi: elenco.filter((i) => i.data === data) })), tx.done]);
    } catch {
      /* storage non disponibile o pieno: si lavora senza copia locale */
    }
  }

  /** Le giornate dell'intervallo dalla copia locale, oppure null se ne manca anche una. */
  private async leggiLocale(aziendaId: number, dal: string, al: string): Promise<Intervento[] | null> {
    try {
      const db = await this.dbLocale.db(aziendaId);
      const trovate = await Promise.all(giorni(dal, al).map((d) => db.get('interventi', d)));
      return trovate.every((g) => !!g) ? trovate.flatMap((g) => g!.interventi) : null;
    } catch {
      return null;
    }
  }

  private async cercaLocale(aziendaId: number, id: number): Promise<Intervento | null> {
    try {
      const tutte = await (await this.dbLocale.db(aziendaId)).getAll('interventi');
      return tutte.flatMap((g) => g.interventi).find((i) => i.id === id) ?? null;
    } catch {
      return null;
    }
  }
  crea(x: InterventoInput) { return this.ricordaMezzo(firstValueFrom(this.http.post<Intervento>(this.url(), x))); }
  modifica(id: number, x: InterventoInput) {
    return this.ricordaMezzo(firstValueFrom(this.http.put<Intervento>(this.url(`/${id}`), x)));
  }
  async elimina(id: number) {
    await firstValueFrom(this.http.delete<void>(this.url(`/${id}`)));
    this.invalidaSuggerimenti();
  }
  riepilogoMese(anno: number, mese: number) {
    return firstValueFrom(this.http.get<RiepilogoMese>(this.url('/riepilogo-mese'), { params: { anno, mese } }));
  }

  /** Suggerimenti personali per il modulo; in cache per la sessione (per azienda), invalidati a ogni salvataggio. */
  suggerimenti(): Promise<Suggerimenti> {
    const azienda = this.azienda.aziendaId()!;
    let p = this.cacheSuggerimenti.get(azienda);
    if (!p) {
      p = firstValueFrom(this.http.get<Suggerimenti>(this.url('/suggerimenti')));
      this.cacheSuggerimenti.set(azienda, p);
      p.catch(() => this.cacheSuggerimenti.delete(azienda));
    }
    return p;
  }

  /** Ultimo intervento del dipendente in quell'indirizzo, o null (204). */
  async ultimaVisita(indirizzoClienteId: number): Promise<Intervento | null> {
    const r = await firstValueFrom(this.http.get<Intervento>(this.url('/ultima-visita'), { params: { indirizzoClienteId }, observe: 'response' }));
    return r.status === 204 ? null : r.body;
  }

  /** Copia tutti i propri interventi di `daData` su `aData`: tutto o niente. */
  async copiaGiornata(daData: string, aData: string): Promise<number> {
    const r = await firstValueFrom(this.http.post<{ creati: number }>(this.url('/copia-giornata'), { daData, aData }));
    this.invalidaSuggerimenti();
    return r.creati;
  }

  invalidaSuggerimenti() { this.cacheSuggerimenti.clear(); }

  /**
   * Ultimo mezzo indicato in questa azienda, da proporre nel prossimo intervento (`null` = nessuno, `undefined` = mai
   * indicato): una squadra sullo stesso furgone deve indicarlo una volta sola.
   */
  ultimoMezzo(): number | null | undefined {
    const v = localStorage.getItem(`${CHIAVE_ULTIMO_MEZZO}:${this.azienda.aziendaId()}`);
    return v === null ? undefined : v === '' ? null : Number(v);
  }

  /** Mezzo da proporre nel prossimo intervento di questa azienda (anche per un intervento salvato in coda). */
  ricordaMezzoUsato(mezzoId: number | null) {
    localStorage.setItem(`${CHIAVE_ULTIMO_MEZZO}:${this.azienda.aziendaId()}`, mezzoId === null ? '' : String(mezzoId));
  }

  private async ricordaMezzo(p: Promise<Intervento>) {
    const i = await p;
    this.invalidaSuggerimenti();
    this.ricordaMezzoUsato(i.mezzoId);
    return i;
  }
}

/** Proposte di lavoro di squadra ricevute dal dipendente corrente. */
@Injectable({ providedIn: 'root' })
export class ProposteService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly interventi = inject(InterventiService);
  private url(p = '') { return this.azienda.url(`proposte${p}`); }

  /** Proposte in attesa, di una data o tutte. */
  elenco(data?: string) {
    return firstValueFrom(this.http.get<Proposta[]>(this.url(), data ? { params: { data } } : {}));
  }

  /** Crea il proprio intervento (senza mezzo né attrezzature); `attivita` = righe modificate prima di confermare. */
  async conferma(id: number, attivita?: RigaAttivitaInput[]) {
    const i = await firstValueFrom(this.http.post<Intervento>(this.url(`/${id}/conferma`), attivita ? { attivita } : {}));
    this.interventi.invalidaSuggerimenti();
    return i;
  }

  ignora(id: number) { return firstValueFrom(this.http.post<void>(this.url(`/${id}/ignora`), {})); }
}

/** L'intervento di un altro dipendente come lo mostra la scheda Oggi: senza tariffe, costi né importi. */
export function daAdmin(i: InterventoAdmin): Intervento {
  return {
    id: i.id, data: i.data, clienteId: i.clienteId, clienteNome: i.clienteNome, indirizzoClienteId: i.indirizzoClienteId,
    indirizzo: i.indirizzo, indirizzoEtichetta: i.indirizzoEtichetta, mezzoId: i.mezzoId, mezzoNome: i.mezzoNome,
    kmManuali: i.kmManuali, note: i.note, minutiTotali: i.minutiTotali,
    attivita: i.attivita.map((r) => ({ tipoAttivitaId: r.tipoAttivitaId, nome: r.nome, minuti: r.minuti, descrizione: r.descrizione })),
    attrezzature: i.attrezzature.map((u) => ({ attrezzaturaId: u.attrezzaturaId, nome: u.nome, unitaMisura: u.unitaMisura, quantita: u.quantita })),
    avvisi: i.avvisi, colleghiIds: i.colleghiIds,
  };
}

/** Interventi di tutti i dipendenti, con gli importi (area amministrativa). */
@Injectable({ providedIn: 'root' })
export class AdminInterventiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(p = '') { return this.azienda.url(`admin/interventi${p}`); }

  elenco(f: FiltroInterventi) {
    const params: Record<string, string | number | boolean> = { anno: f.anno, mese: f.mese };
    if (f.dipendenteId) params['dipendenteId'] = f.dipendenteId;
    if (f.clienteId) params['clienteId'] = f.clienteId;
    if (f.anomalie) params['anomalie'] = true;
    if (f.pagina) params['pagina'] = f.pagina;
    if (f.perPagina) params['perPagina'] = f.perPagina;
    return firstValueFrom(this.http.get<PaginaInterventi>(this.url(), { params }));
  }
  leggi(id: number) { return firstValueFrom(this.http.get<InterventoAdmin>(this.url(`/${id}`))); }
  /** Interventi di una giornata di un dipendente, con importi e avvisi. */
  giornata(dipendenteId: number, data: string) {
    return firstValueFrom(this.http.get<InterventoAdmin[]>(this.url('/giornata'), { params: { dipendenteId, data } }));
  }
  /** `dipendenteId` obbligatorio: l'intervento è di quel dipendente, registrato dall'amministratore. */
  crea(x: InterventoInput & { dipendenteId: number }) { return firstValueFrom(this.http.post<InterventoAdmin>(this.url(), x)); }
  modifica(id: number, x: InterventoInput) { return firstValueFrom(this.http.put<InterventoAdmin>(this.url(`/${id}`), x)); }
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }
}
