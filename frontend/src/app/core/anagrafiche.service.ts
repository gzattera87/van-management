import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import {
  Attrezzatura, AttrezzaturaInput, Dipendente, DipendenteInput, Impostazioni, Mezzo, MezzoInput,
  TipoAttivita, TipoAttivitaInput,
} from './modelli';

export type Elenco = 'tipi-attivita' | 'attrezzature' | 'mezzi';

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

  tipiAttivita() { return firstValueFrom(this.http.get<TipoAttivita[]>(this.url('tipi-attivita'))); }
  salvaTipoAttivita(x: TipoAttivitaInput, id?: number) { return this.salva<TipoAttivita>('tipi-attivita', x, id); }

  attrezzature() { return firstValueFrom(this.http.get<Attrezzatura[]>(this.url('attrezzature'))); }
  salvaAttrezzatura(x: AttrezzaturaInput, id?: number) { return this.salva<Attrezzatura>('attrezzature', x, id); }

  mezzi() { return firstValueFrom(this.http.get<Mezzo[]>(this.url('mezzi'))); }
  salvaMezzo(x: MezzoInput, id?: number) { return this.salva<Mezzo>('mezzi', x, id); }

  /** `true` se l'elemento era in uso ed è stato solo disattivato. */
  async elimina(elenco: Elenco, id: number): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.url(`${elenco}/${id}`)));
    return r?.disattivato === true;
  }

  riordina(elenco: 'tipi-attivita' | 'attrezzature', ids: number[]) {
    return firstValueFrom(this.http.put<void>(this.url(`${elenco}/ordine`), { ids }));
  }

  impostazioni() { return firstValueFrom(this.http.get<Impostazioni>(this.url('impostazioni'))); }
  salvaImpostazioni(x: Impostazioni) { return firstValueFrom(this.http.put<Impostazioni>(this.url('impostazioni'), x)); }

  private salva<T>(elenco: Elenco, x: object, id?: number) {
    return firstValueFrom(id
      ? this.http.put<T>(this.url(`${elenco}/${id}`), x)
      : this.http.post<T>(this.url(elenco), x));
  }
}
