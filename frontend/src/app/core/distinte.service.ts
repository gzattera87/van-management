import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import type { Articolo, Pagina, TipoLavorazione } from './modelli';

export type StatoDistinta = 'Bozza' | 'Attiva' | 'Archiviata';

export interface VersioneDistinta {
  id: number;
  versione: number;
  stato: StatoDistinta;
  attivataIl: string | null;
  modificatoIl: string;
}

export interface RigaDistinta {
  articoloId: number;
  codice: string;
  descrizione: string;
  unita: string;
  quantita: number | null;
  scartoPercento: number | null;
  note: string | null;
}

export interface FaseDistinta {
  tipoLavorazioneId: number;
  lavorazione: string;
  descrizione: string | null;
  minuti: number | null;
}

export interface Distinta {
  id: number;
  articoloId: number;
  versione: number;
  stato: StatoDistinta;
  note: string | null;
  attivataIl: string | null;
  /** Da rimandare al salvataggio: il server rifiuta se la bozza è cambiata nel frattempo. */
  revisione: number;
  righe: RigaDistinta[];
  fasi: FaseDistinta[];
}

export interface ComponenteMancante {
  articoloId: number;
  codice: string;
  descrizione: string;
}

/** Importi, ore e peso li calcola il server. */
export interface CalcoloDistinta {
  costo: number;
  prezzoSuggerito: number;
  minuti: number;
  pesoKg: number;
  prezzoListino: number;
  differenza: number;
  senzaCosto: ComponenteMancante[];
  senzaPeso: ComponenteMancante[];
}

export interface UtilizzoArticolo {
  distintaId: number;
  articoloId: number;
  codice: string;
  descrizione: string;
  versione: number;
  stato: StatoDistinta;
  quantita: number;
  unita: string;
}

/** Distinte base dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class DistinteService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private get<T>(p: string, params?: Record<string, string>) {
    return firstValueFrom(this.http.get<T>(this.azienda.url(`gestione/${p}`), { params }));
  }
  private post<T>(p: string, corpo: unknown) {
    return firstValueFrom(this.http.post<T>(this.azienda.url(`gestione/${p}`), corpo));
  }

  versioni(articoloId: number) {
    return this.get<VersioneDistinta[]>(`articoli/${articoloId}/distinte`);
  }
  crea(articoloId: number, copiaDa: number | null = null) {
    return this.post<Distinta>(`articoli/${articoloId}/distinte`, { copiaDa });
  }
  distinta(id: number) {
    return this.get<Distinta>(`distinte/${id}`);
  }
  salva(x: Distinta) {
    return firstValueFrom(
      this.http.put<Distinta>(this.azienda.url(`gestione/distinte/${x.id}`), {
        revisione: x.revisione,
        note: x.note,
        righe: x.righe.map((r) => ({
          articoloId: r.articoloId,
          quantita: r.quantita ?? 0,
          scartoPercento: r.scartoPercento ?? 0,
          note: r.note,
        })),
        fasi: x.fasi.map((f) => ({
          tipoLavorazioneId: f.tipoLavorazioneId,
          minuti: f.minuti ?? 0,
          descrizione: f.descrizione,
        })),
      }),
    );
  }
  attiva(id: number) {
    return this.post<Distinta>(`distinte/${id}/attiva`, {});
  }
  elimina(id: number) {
    return firstValueFrom(this.http.delete<void>(this.azienda.url(`gestione/distinte/${id}`)));
  }
  calcolo(id: number) {
    return this.get<CalcoloDistinta>(`distinte/${id}/calcolo`);
  }
  usatoIn(articoloId: number) {
    return this.get<UtilizzoArticolo[]>(`articoli/${articoloId}/usato-in`);
  }

  cercaArticoli(q: string) {
    return this.get<Articolo[]>('articoli/cerca', { q });
  }
  /** Anche le disattivate: una bozza può averne una. */
  async lavorazioni() {
    const tutte = { dimensione: '200', attivi: 'false' };
    return (await this.get<Pagina<TipoLavorazione>>('tipi-lavorazione', tutte)).elementi;
  }
}
