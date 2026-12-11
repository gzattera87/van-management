import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import {
  AnteprimaInvito, Attrezzatura, AttrezzaturaInput, Cliente, ClienteInput, ContrattoCanone, ContrattoCanoneInput, Dipendente, DipendenteInput, EsitoRicalcolo, Impostazioni,
  IndirizzoCliente, IndirizzoInput, Invito, Mezzo, MezzoInput, Sede, SedeInput, TipoAttivita, TipoAttivitaInput, UnitaMisura,
  UnitaMisuraInput,
} from './modelli';

export type Elenco = 'tipi-attivita' | 'unita-misura' | 'attrezzature' | 'mezzi';

/** Chiamate all'area amministrativa delle anagrafiche dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class AnagraficheService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(p: string) { return this.azienda.url(`admin/${p}`); }

  dipendenti() { return firstValueFrom(this.http.get<Dipendente[]>(this.url('dipendenti'))); }
  salvaDipendente(d: DipendenteInput, id?: number) {
    return firstValueFrom(id
      ? this.http.put<Dipendente>(this.url(`dipendenti/${id}`), d)
      : this.http.post<Dipendente>(this.url('dipendenti'), d));
  }
  impostaAttivoDipendente(id: number, attivo: boolean) {
    return firstValueFrom(this.http.post<void>(this.url(`dipendenti/${id}/${attivo ? 'riattiva' : 'disattiva'}`), null));
  }

  // --- Inviti ---

  /** `null` se il dipendente non ha un invito attivo (204). */
  invito(id: number): Promise<Invito | null> { return firstValueFrom(this.http.get<Invito | null>(this.url(`dipendenti/${id}/invito`))); }
  generaInvito(id: number): Promise<Invito> { return firstValueFrom(this.http.post<Invito>(this.url(`dipendenti/${id}/invito`), null)); }
  revocaInvito(id: number): Promise<void> { return firstValueFrom(this.http.delete<void>(this.url(`dipendenti/${id}/invito`))); }

  // Chi apre il link non ha ancora un'azienda corrente: rotte fuori da /aziende.
  anteprimaInvito(codice: string): Promise<AnteprimaInvito> { return firstValueFrom(this.http.get<AnteprimaInvito>(this.urlInvito(codice))); }
  accettaInvito(codice: string): Promise<{ aziendaId: number }> {
    return firstValueFrom(this.http.post<{ aziendaId: number }>(`${this.urlInvito(codice)}/accetta`, null));
  }
  private urlInvito(codice: string): string { return `${environment.apiBase}/api/v1/inviti/${encodeURIComponent(codice)}`; }

  tipiAttivita() { return firstValueFrom(this.http.get<TipoAttivita[]>(this.url('tipi-attivita'))); }
  salvaTipoAttivita(x: TipoAttivitaInput, id?: number) { return this.salva<TipoAttivita>('tipi-attivita', x, id); }

  unitaMisura(): Promise<UnitaMisura[]> { return firstValueFrom(this.http.get<UnitaMisura[]>(this.url('unita-misura'))); }
  salvaUnitaMisura(x: UnitaMisuraInput, id?: number): Promise<UnitaMisura> { return this.salva<UnitaMisura>('unita-misura', x, id); }

  attrezzature() { return firstValueFrom(this.http.get<Attrezzatura[]>(this.url('attrezzature'))); }
  salvaAttrezzatura(x: AttrezzaturaInput, id?: number) { return this.salva<Attrezzatura>('attrezzature', x, id); }

  mezzi() { return firstValueFrom(this.http.get<Mezzo[]>(this.url('mezzi'))); }
  salvaMezzo(x: MezzoInput, id?: number) { return this.salva<Mezzo>('mezzi', x, id); }

  /** `true` se l'elemento era in uso ed è stato solo disattivato. */
  async elimina(elenco: Elenco, id: number): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.url(`${elenco}/${id}`)));
    return r?.disattivato === true;
  }

  riordina(elenco: Exclude<Elenco, 'mezzi'>, ids: number[]): Promise<void> {
    return firstValueFrom(this.http.put<void>(this.url(`${elenco}/ordine`), { ids }));
  }

  impostazioni() { return firstValueFrom(this.http.get<Impostazioni>(this.url('impostazioni'))); }
  salvaImpostazioni(x: Impostazioni) { return firstValueFrom(this.http.put<Impostazioni>(this.url('impostazioni'), x)); }

  // --- Clienti, indirizzi e distanze ---

  clienti(filtro: { q?: string; attivi?: boolean; daVerificare?: boolean } = {}) {
    const params: Record<string, string> = {};
    if (filtro.q?.trim()) params['q'] = filtro.q.trim();
    if (filtro.attivi !== undefined) params['attivi'] = String(filtro.attivi);
    if (filtro.daVerificare !== undefined) params['daVerificare'] = String(filtro.daVerificare);
    return firstValueFrom(this.http.get<Cliente[]>(this.url('clienti'), { params }));
  }
  cliente(id: number) { return firstValueFrom(this.http.get<Cliente>(this.url(`clienti/${id}`))); }
  salvaCliente(c: ClienteInput, id?: number) {
    return firstValueFrom(id
      ? this.http.put<Cliente>(this.url(`clienti/${id}`), c)
      : this.http.post<Cliente>(this.url('clienti'), c));
  }
  /** `true` se il cliente era in uso ed è stato solo disattivato. */
  async eliminaCliente(id: number): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.url(`clienti/${id}`)));
    return r?.disattivato === true;
  }
  confermaCliente(id: number) { return firstValueFrom(this.http.post<Cliente>(this.url(`clienti/${id}/conferma`), null)); }
  unisciCliente(id: number, destinazioneId: number) {
    return firstValueFrom(this.http.post<Cliente>(this.url(`clienti/${id}/unisci-a/${destinazioneId}`), null));
  }

  salvaIndirizzo(x: IndirizzoInput, ids: { clienteId: number } | { id: number }) {
    return firstValueFrom('id' in ids
      ? this.http.put<IndirizzoCliente>(this.url(`indirizzi/${ids.id}`), x)
      : this.http.post<IndirizzoCliente>(this.url(`clienti/${ids.clienteId}/indirizzi`), x));
  }
  /** `true` se l'indirizzo era in uso ed è stato solo disattivato. */
  async eliminaIndirizzo(id: number): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.url(`indirizzi/${id}`)));
    return r?.disattivato === true;
  }
  /** Km → distanza Manuale; null → torna al calcolo automatico. */
  distanzaManuale(id: number, distanzaKm: number | null) {
    return firstValueFrom(this.http.put<IndirizzoCliente>(this.url(`indirizzi/${id}/distanza`), { distanzaKm }));
  }
  ricalcolaIndirizzo(id: number) { return firstValueFrom(this.http.post<IndirizzoCliente>(this.url(`indirizzi/${id}/ricalcola`), null)); }

  // --- Canoni ---

  canoniCliente(clienteId: number) { return firstValueFrom(this.http.get<ContrattoCanone[]>(this.url(`clienti/${clienteId}/canoni`))); }
  salvaCanone(x: ContrattoCanoneInput, ids: { clienteId: number } | { id: number }) {
    return firstValueFrom('id' in ids
      ? this.http.put<ContrattoCanone>(this.url(`canoni/${ids.id}`), x)
      : this.http.post<ContrattoCanone>(this.url(`clienti/${ids.clienteId}/canoni`), x));
  }
  eliminaCanone(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`canoni/${id}`))); }

  caricaLogo(file: Blob): Promise<{ versione: string }> {
    const corpo = new FormData();
    corpo.append('file', file, 'logo');
    return firstValueFrom(this.http.put<{ versione: string }>(this.url('impostazioni/logo'), corpo));
  }
  rimuoviLogo(): Promise<void> { return firstValueFrom(this.http.delete<void>(this.url('impostazioni/logo'))); }

  sede() { return firstValueFrom(this.http.get<Sede>(this.url('impostazioni/sede'))); }
  salvaSede(x: SedeInput) { return firstValueFrom(this.http.put<Sede>(this.url('impostazioni/sede'), x)); }
  /** Un blocco del ricalcolo guidato: da ripetere finché `rimanenti` è 0. */
  ricalcolaDistanze(blocco = 20) {
    return firstValueFrom(this.http.post<EsitoRicalcolo>(this.url('distanze/ricalcola'), null, { params: { blocco } }));
  }

  private salva<T>(elenco: Elenco, x: object, id?: number) {
    return firstValueFrom(id
      ? this.http.put<T>(this.url(`${elenco}/${id}`), x)
      : this.http.post<T>(this.url(elenco), x));
  }
}
