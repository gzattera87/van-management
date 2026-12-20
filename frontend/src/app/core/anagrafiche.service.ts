import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import {
  AnteprimaInvito,
  Costo,
  Dipendente,
  DipendenteInput,
  Impostazioni,
  Invito,
  Pagina,
  QueryElenco,
  StatoBackup,
  UnitaMisura,
  UnitaMisuraInput,
} from './modelli';

/** Elementi per pagina negli elenchi (il server ne accetta al massimo 200). */
export const DIMENSIONE_PAGINA = 50;

/** Parametri comuni degli elenchi: `attivi=false` include anche i disattivati. */
export function parametriElenco(query: QueryElenco): Record<string, string> {
  const p: Record<string, string> = { pagina: String(query.pagina), dimensione: String(DIMENSIONE_PAGINA) };
  if (query.q.trim()) p['q'] = query.q.trim();
  if (query.ordina) p['ordina'] = query.ordina;
  if (query.disattivati) p['attivi'] = 'false';
  Object.assign(p, query.filtri);
  return p;
}

/** Anagrafiche e impostazioni dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class AnagraficheService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p: string) {
    return this.azienda.url(p);
  }
  private get<T>(p: string, params?: Record<string, string>) {
    return firstValueFrom(this.http.get<T>(this.url(p), { params }));
  }
  private post<T>(p: string, corpo: unknown) {
    return firstValueFrom(this.http.post<T>(this.url(p), corpo));
  }
  private put<T>(p: string, corpo: unknown) {
    return firstValueFrom(this.http.put<T>(this.url(p), corpo));
  }
  private delete<T = void>(p: string) {
    return firstValueFrom(this.http.delete<T>(this.url(p)));
  }

  // --- Dipendenti (solo Amministratore) ---

  dipendenti(q: QueryElenco) {
    return this.get<Pagina<Dipendente>>('admin/dipendenti', parametriElenco(q));
  }
  dipendente(id: number) {
    return this.get<Dipendente>(`admin/dipendenti/${id}`);
  }
  salvaDipendente(d: DipendenteInput, id?: number) {
    return id ? this.put<Dipendente>(`admin/dipendenti/${id}`, d) : this.post<Dipendente>('admin/dipendenti', d);
  }
  disattivaDipendente(id: number) {
    return this.delete(`admin/dipendenti/${id}`);
  }
  riattivaDipendente(id: number) {
    return this.post<void>(`admin/dipendenti/${id}/riattiva`, null);
  }
  costi(id: number) {
    return this.get<Costo[]>(`admin/dipendenti/${id}/costi`);
  }
  aggiungiCosto(id: number, costo: { dal: string; costoOrario: number }) {
    return this.post<Costo>(`admin/dipendenti/${id}/costi`, costo);
  }
  eliminaCosto(id: number, costoId: number) {
    return this.delete(`admin/dipendenti/${id}/costi/${costoId}`);
  }

  // --- Inviti ---

  /** `null` se il dipendente non ha un invito attivo (204). */
  invito(id: number) {
    return this.get<Invito | null>(`admin/dipendenti/${id}/invito`);
  }
  generaInvito(id: number) {
    return this.post<Invito>(`admin/dipendenti/${id}/invito`, null);
  }
  revocaInvito(id: number) {
    return this.delete(`admin/dipendenti/${id}/invito`);
  }

  // Chi apre il link non ha ancora un'azienda corrente: rotte fuori da /aziende.
  anteprimaInvito(codice: string): Promise<AnteprimaInvito> {
    return firstValueFrom(this.http.get<AnteprimaInvito>(this.urlInvito(codice)));
  }
  accettaInvito(codice: string): Promise<{ aziendaId: number }> {
    return firstValueFrom(this.http.post<{ aziendaId: number }>(`${this.urlInvito(codice)}/accetta`, null));
  }
  private urlInvito(codice: string): string {
    return `${environment.apiBase}/api/v1/inviti/${encodeURIComponent(codice)}`;
  }

  // --- Unità di misura (Amministratore e Ufficio) ---

  unitaMisura(q: QueryElenco) {
    return this.get<Pagina<UnitaMisura>>('gestione/unita-misura', parametriElenco(q));
  }
  unita(id: number) {
    return this.get<UnitaMisura>(`gestione/unita-misura/${id}`);
  }
  salvaUnita(x: UnitaMisuraInput, id?: number) {
    return id
      ? this.put<UnitaMisura>(`gestione/unita-misura/${id}`, x)
      : this.post<UnitaMisura>('gestione/unita-misura', x);
  }
  /** `true` se l'unità era in uso ed è stata solo disattivata. */
  async eliminaUnita(id: number): Promise<boolean> {
    const r = await this.delete<{ disattivato?: boolean } | null>(`gestione/unita-misura/${id}`);
    return r?.disattivato === true;
  }

  // --- Impostazioni (solo Amministratore) ---

  impostazioni() {
    return this.get<Impostazioni>('admin/impostazioni');
  }
  salvaImpostazioni(x: Impostazioni) {
    return this.put<Impostazioni>('admin/impostazioni', x);
  }
  statoBackup() {
    return this.get<StatoBackup>('admin/impostazioni/backup');
  }
  caricaLogo(file: Blob) {
    const corpo = new FormData();
    corpo.append('file', file, 'logo');
    return this.put<{ versione: string }>('admin/impostazioni/logo', corpo);
  }
  rimuoviLogo() {
    return this.delete('admin/impostazioni/logo');
  }
}
