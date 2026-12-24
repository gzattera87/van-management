import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { DbLocaleService } from './db-locale.service';

/** Un lavoro dell'agenda personale: nessun prezzo né costo. */
export interface VoceAgenda {
  lavoroId: number;
  data: string;
  oraInizio: string | null;
  minuti: number;
  commessaId: number;
  commessaAnno: number;
  commessaNumero: number;
  commessaTitolo: string;
  veicolo: string | null;
  faseId: number;
  fase: string;
  note: string | null;
  registrati: number;
}

export interface LinkCalendario {
  url: string;
  webcalUrl: string;
  googleUrl: string;
}

const CHIAVE = 'agenda';

/** La propria agenda, con copia sul dispositivo per consultarla senza rete, e il link al calendario personale. */
@Injectable({ providedIn: 'root' })
export class AgendaService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly dbLocale = inject(DbLocaleService);

  /** Dal server, aggiornando la copia locale. */
  async scarica(dal: string, al: string): Promise<VoceAgenda[]> {
    const id = this.azienda.aziendaId();
    const voci = await firstValueFrom(
      this.http.get<VoceAgenda[]>(this.azienda.url('agenda'), { params: new HttpParams({ fromObject: { dal, al } }) }),
    );
    if (id !== null) {
      try {
        await (await this.dbLocale.db(id)).put('officina', voci, CHIAVE);
      } catch {
        /* storage non disponibile */
      }
    }
    return voci;
  }

  /** L'ultima agenda scaricata. */
  async locale(): Promise<VoceAgenda[]> {
    const id = this.azienda.aziendaId();
    if (id === null) return [];
    try {
      return ((await (await this.dbLocale.db(id)).get('officina', CHIAVE)) as VoceAgenda[] | undefined) ?? [];
    } catch {
      return [];
    }
  }

  calendario(): Promise<LinkCalendario> {
    return firstValueFrom(this.http.get<LinkCalendario>(this.azienda.url('calendario')));
  }

  rigeneraCalendario(): Promise<LinkCalendario> {
    return firstValueFrom(this.http.post<LinkCalendario>(this.azienda.url('calendario/rigenera'), {}));
  }
}
