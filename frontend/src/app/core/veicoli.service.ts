import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { numero } from './formati';
import type { Pagina, QueryElenco } from './modelli';

export interface VeicoloInput {
  targa: string | null;
  telaio: string | null;
  marca: string;
  modello: string;
  versione: string | null;
  anno: number | null;
  massaMassimaKg: number | null;
  massaInOrdineDiMarciaKg: number | null;
  postiOmologati: number | null;
  lunghezzaMm: number | null;
  primaImmatricolazione: string | null;
  chilometri: number | null;
  chilometriAl: string | null;
  proprietarioId: number | null;
  note: string | null;
  attivo: boolean;
}

export interface PeriodoProprieta {
  soggettoId: number;
  proprietario: string;
  dal: string;
  al: string | null;
}

export interface Veicolo extends VeicoloInput {
  id: number;
  proprietario: string | null;
  /** Massa massima meno massa in ordine di marcia, calcolata dal server. */
  portataKg: number | null;
  /** Dal più recente; presente solo nella scheda del singolo veicolo. */
  storico: PeriodoProprieta[] | null;
}

export function veicoloVuoto(proprietarioId: number | null = null): VeicoloInput {
  return {
    targa: null,
    telaio: null,
    marca: '',
    modello: '',
    versione: null,
    anno: null,
    massaMassimaKg: null,
    massaInOrdineDiMarciaKg: null,
    postiOmologati: null,
    lunghezzaMm: null,
    primaImmatricolazione: null,
    chilometri: null,
    chilometriAl: null,
    proprietarioId,
    note: null,
    attivo: true,
  };
}

/** Id del veicolo che ha già la stessa targa o lo stesso telaio (409), se l'errore è quello. */
export function veicoloEsistente(e: unknown): number | null {
  return e instanceof HttpErrorResponse && e.status === 409 ? (e.error?.veicoloId ?? null) : null;
}

/** I campi numerici di un input arrivano come testo, vuoto compreso. */
function corpo(x: VeicoloInput): VeicoloInput {
  return {
    ...x,
    anno: numero(x.anno),
    massaMassimaKg: numero(x.massaMassimaKg),
    massaInOrdineDiMarciaKg: numero(x.massaInOrdineDiMarciaKg),
    postiOmologati: numero(x.postiOmologati),
    lunghezzaMm: numero(x.lunghezzaMm),
    primaImmatricolazione: x.primaImmatricolazione || null,
    chilometri: numero(x.chilometri),
    chilometriAl: x.chilometriAl || null,
  };
}

/** Veicoli dell'azienda corrente, con proprietario e storico dei passaggi. */
@Injectable({ providedIn: 'root' })
export class VeicoliService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p = '') {
    return this.azienda.url(`gestione/veicoli${p}`);
  }

  veicoli(q: QueryElenco) {
    return firstValueFrom(this.http.get<Pagina<Veicolo>>(this.url(), { params: parametriElenco(q) }));
  }
  veicolo(id: number) {
    return firstValueFrom(this.http.get<Veicolo>(this.url(`/${id}`)));
  }
  delSoggetto(soggettoId: number) {
    return firstValueFrom(this.http.get<Veicolo[]>(this.azienda.url(`gestione/soggetti/${soggettoId}/veicoli`)));
  }
  salva(x: VeicoloInput, id?: number) {
    return firstValueFrom(
      id ? this.http.put<Veicolo>(this.url(`/${id}`), corpo(x)) : this.http.post<Veicolo>(this.url(), corpo(x)),
    );
  }
  /** `true` se il veicolo era in uso ed è stato solo disattivato. */
  async elimina(id: number): Promise<boolean> {
    const r = await firstValueFrom(this.http.delete<{ disattivato?: boolean } | null>(this.url(`/${id}`)));
    return r?.disattivato === true;
  }
  passaggio(id: number, soggettoId: number, dal: string) {
    return firstValueFrom(this.http.post<Veicolo>(this.url(`/${id}/passaggio`), { soggettoId, dal }));
  }
}
