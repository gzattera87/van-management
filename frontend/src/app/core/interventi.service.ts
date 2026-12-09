import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { FiltroInterventi, Intervento, InterventoAdmin, InterventoInput, PaginaInterventi, RiepilogoMese } from './modelli';

const CHIAVE_ULTIMO_MEZZO = 'ultimoMezzo';

/** I propri interventi (schede Oggi e Storico): l'API non restituisce prezzi né importi. */
@Injectable({ providedIn: 'root' })
export class InterventiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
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
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }
  riepilogoMese(anno: number, mese: number) {
    return firstValueFrom(this.http.get<RiepilogoMese>(this.url('/riepilogo-mese'), { params: { anno, mese } }));
  }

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
    localStorage.setItem(`${CHIAVE_ULTIMO_MEZZO}:${this.azienda.aziendaId()}`, i.mezzoId === null ? '' : String(i.mezzoId));
    return i;
  }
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
