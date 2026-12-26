import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import type { Pagina, QueryElenco } from './modelli';

export type FormaSoggetto = 'Privato' | 'Azienda' | 'Ente';
export type StatoCliente = 'Potenziale' | 'Cliente';
export type Ruolo = 'cliente' | 'potenziale' | 'fornitore';

export const FORME: FormaSoggetto[] = ['Privato', 'Azienda', 'Ente'];

export interface SoggettoInput {
  forma: FormaSoggetto;
  statoCliente: StatoCliente | null;
  fornitore: boolean;
  denominazione: string | null;
  nome: string | null;
  cognome: string | null;
  partitaIva: string | null;
  idPaese: string;
  codiceFiscale: string | null;
  codiceSdi: string | null;
  pec: string | null;
  email: string | null;
  telefono: string | null;
  via: string | null;
  cap: string | null;
  comune: string | null;
  provincia: string | null;
  consegnaDiversa: boolean;
  consegnaVia: string | null;
  consegnaCap: string | null;
  consegnaComune: string | null;
  consegnaProvincia: string | null;
  origine: string | null;
  prossimoContatto: string | null;
  note: string | null;
  attivo: boolean;
  /** Listino di vendita proposto nei suoi nuovi documenti; null = prezzo base. */
  listinoId: number | null;
  /** Pagamento abituale come cliente; null = predefiniti dell'azienda. */
  condizioneVenditaId: number | null;
  modalitaVenditaId: number | null;
  /** Pagamento abituale come fornitore. */
  condizioneAcquistoId: number | null;
  modalitaAcquistoId: number | null;
}

export interface Soggetto extends SoggettoInput {
  id: number;
  nomeCompleto: string;
}

export interface Contatto {
  id: number;
  nome: string;
  ruolo: string | null;
  telefono: string | null;
  email: string | null;
  principale: boolean;
}
export type ContattoInput = Omit<Contatto, 'id'>;

export interface Nota {
  id: number;
  data: string;
  testo: string;
  autore: string | null;
}

export interface SoggettoSimile {
  id: number;
  nomeCompleto: string;
  statoCliente: StatoCliente | null;
  fornitore: boolean;
  telefono: string | null;
  email: string | null;
  attivo: boolean;
  motivi: string[];
}

export interface DaRicontattare {
  id: number;
  nomeCompleto: string;
  prossimoContatto: string;
  giorniRitardo: number;
  telefono: string | null;
  email: string | null;
  ultimaNota: string | null;
}

export interface FornitoreArticolo {
  soggettoId: number;
  fornitore: string;
  codiceFornitore: string | null;
  prezzo: number;
  giorniConsegna: number | null;
  preferito: boolean;
  aggiornatoIl: string;
}
export type FornitoreArticoloInput = Pick<
  FornitoreArticolo,
  'codiceFornitore' | 'prezzo' | 'giorniConsegna' | 'preferito'
>;

export function soggettoVuoto(statoCliente: StatoCliente | null, fornitore = false): SoggettoInput {
  return {
    listinoId: null,
    condizioneVenditaId: null,
    modalitaVenditaId: null,
    condizioneAcquistoId: null,
    modalitaAcquistoId: null,
    forma: fornitore ? 'Azienda' : 'Privato',
    statoCliente,
    fornitore,
    denominazione: null,
    nome: null,
    cognome: null,
    partitaIva: null,
    idPaese: 'IT',
    codiceFiscale: null,
    codiceSdi: null,
    pec: null,
    email: null,
    telefono: null,
    via: null,
    cap: null,
    comune: null,
    provincia: null,
    consegnaDiversa: false,
    consegnaVia: null,
    consegnaCap: null,
    consegnaComune: null,
    consegnaProvincia: null,
    origine: null,
    prossimoContatto: null,
    note: null,
    attivo: true,
  };
}

/** Come il nome completo calcolato dal server: serve a cercare i simili prima di salvare. */
export function nomeDi(s: SoggettoInput): string {
  return s.forma === 'Privato' ? `${s.cognome ?? ''} ${s.nome ?? ''}`.trim() : (s.denominazione ?? '').trim();
}

/** Id del soggetto che ha già la stessa partita IVA o codice fiscale (409), se l'errore è quello. */
export function soggettoEsistente(e: unknown): number | null {
  return e instanceof HttpErrorResponse && e.status === 409 ? (e.error?.soggettoId ?? null) : null;
}

/** Clienti, potenziali, fornitori, diario e fornitori degli articoli dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class SoggettiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p = '') {
    return this.azienda.url(`gestione/soggetti${p}`);
  }
  private get<T>(url: string, params?: Record<string, string>) {
    return firstValueFrom(this.http.get<T>(url, { params }));
  }

  soggetti(q: QueryElenco) {
    return this.get<Pagina<Soggetto>>(this.url(), parametriElenco(q));
  }
  /** Per i campi di scelta: i primi 20 fornitori che contengono il testo. */
  async cercaFornitori(q: string) {
    return (await this.get<Pagina<Soggetto>>(this.url(), { ruolo: 'fornitore', q, dimensione: '20' })).elementi;
  }
  soggetto(id: number) {
    return this.get<Soggetto>(this.url(`/${id}`));
  }
  salva(x: SoggettoInput, id?: number) {
    return firstValueFrom(
      id ? this.http.put<Soggetto>(this.url(`/${id}`), x) : this.http.post<Soggetto>(this.url(), x),
    );
  }
  /** `true` se il soggetto era in uso ed è stato solo disattivato. */
  async elimina(id: number): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.url(`/${id}`)));
    return r?.disattivato === true;
  }
  diventaCliente(id: number) {
    return firstValueFrom(this.http.post<Soggetto>(this.url(`/${id}/diventa-cliente`), null));
  }
  simili(x: SoggettoInput, escludi?: number) {
    const p: Record<string, string> = {};
    const nome = nomeDi(x);
    if (nome) p['nome'] = nome;
    if (x.email) p['email'] = x.email;
    if (x.telefono) p['telefono'] = x.telefono;
    if (escludi) p['escludi'] = String(escludi);
    return this.get<SoggettoSimile[]>(this.url('/simili'), p);
  }
  daRicontattare() {
    return this.get<DaRicontattare[]>(this.url('/da-ricontattare'));
  }

  contatti(id: number) {
    return this.get<Contatto[]>(this.url(`/${id}/contatti`));
  }
  salvaContatto(id: number, x: ContattoInput, contattoId?: number) {
    return firstValueFrom(
      contattoId
        ? this.http.put<Contatto>(this.url(`/${id}/contatti/${contattoId}`), x)
        : this.http.post<Contatto>(this.url(`/${id}/contatti`), x),
    );
  }
  eliminaContatto(id: number, contattoId: number) {
    return firstValueFrom(this.http.delete<void>(this.url(`/${id}/contatti/${contattoId}`)));
  }

  note(id: number) {
    return this.get<Nota[]>(this.url(`/${id}/note`));
  }
  aggiungiNota(id: number, testo: string) {
    return firstValueFrom(this.http.post<Nota>(this.url(`/${id}/note`), { testo }));
  }

  private urlFornitori(articoloId: number, soggettoId?: number) {
    return this.azienda.url(
      `gestione/articoli/${articoloId}/fornitori${soggettoId === undefined ? '' : `/${soggettoId}`}`,
    );
  }
  fornitori(articoloId: number) {
    return this.get<FornitoreArticolo[]>(this.urlFornitori(articoloId));
  }
  salvaFornitore(articoloId: number, soggettoId: number, x: FornitoreArticoloInput) {
    return firstValueFrom(this.http.put<FornitoreArticolo[]>(this.urlFornitori(articoloId, soggettoId), x));
  }
  eliminaFornitore(articoloId: number, soggettoId: number) {
    return firstValueFrom(this.http.delete<void>(this.urlFornitori(articoloId, soggettoId)));
  }
}
