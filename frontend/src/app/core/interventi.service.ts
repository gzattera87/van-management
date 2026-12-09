import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import {
  FiltroInterventi, Intervento, InterventoAdmin, InterventoInput, PaginaInterventi, Proposta, RiepilogoMese, RigaAttivitaInput,
  Suggerimenti,
} from './modelli';

const CHIAVE_ULTIMO_MEZZO = 'ultimoMezzo';

/** I propri interventi (schede Oggi e Storico): l'API non restituisce prezzi né importi. */
@Injectable({ providedIn: 'root' })
export class InterventiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly cacheSuggerimenti = new Map<number, Promise<Suggerimenti>>();
  private url(p = '') { return this.azienda.url(`interventi${p}`); }

  /** Interventi dal giorno `dal` al giorno `al` compresi (al massimo 62 giorni). */
  elenco(dal: string, al = dal) {
    return firstValueFrom(this.http.get<Intervento[]>(this.url(), { params: { dal, al } }));
  }
  leggi(id: number) { return firstValueFrom(this.http.get<Intervento>(this.url(`/${id}`))); }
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

  private async ricordaMezzo(p: Promise<Intervento>) {
    const i = await p;
    this.invalidaSuggerimenti();
    localStorage.setItem(`${CHIAVE_ULTIMO_MEZZO}:${this.azienda.aziendaId()}`, i.mezzoId === null ? '' : String(i.mezzoId));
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
  /** `dipendenteId` obbligatorio: l'intervento è di quel dipendente, registrato dall'amministratore. */
  crea(x: InterventoInput & { dipendenteId: number }) { return firstValueFrom(this.http.post<InterventoAdmin>(this.url(), x)); }
  modifica(id: number, x: InterventoInput) { return firstValueFrom(this.http.put<InterventoAdmin>(this.url(`/${id}`), x)); }
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }
}
