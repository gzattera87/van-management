import type { HttpResponse } from '@angular/common/http';
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { scaricaFile } from './file';
import { nomeDaContentDisposition } from './periodi.service';

/** Anagrafiche importabili da Excel (segmento della rotta dell'API). */
export type Anagrafica = 'clienti' | 'dipendenti' | 'tipi-attivita' | 'unita-misura' | 'attrezzature' | 'mezzi';

export const ANAGRAFICHE: Record<Anagrafica, { titolo: string; plurale: string; singolare: string }> = {
  clienti: { titolo: 'clienti', plurale: 'clienti importati', singolare: 'cliente importato' },
  dipendenti: { titolo: 'dipendenti', plurale: 'dipendenti importati', singolare: 'dipendente importato' },
  'tipi-attivita': {
    titolo: 'tipi di attività',
    plurale: 'tipi di attività importati',
    singolare: 'tipo di attività importato',
  },
  'unita-misura': {
    titolo: 'unità di misura',
    plurale: 'unità di misura importate',
    singolare: 'unità di misura importata',
  },
  attrezzature: { titolo: 'attrezzature', plurale: 'attrezzature importate', singolare: 'attrezzatura importata' },
  mezzi: { titolo: 'mezzi', plurale: 'mezzi importati', singolare: 'mezzo importato' },
};

export function anagraficaValida(x: string | null): x is Anagrafica {
  return x !== null && x in ANAGRAFICHE;
}

export type StatoElemento = 'Valido' | 'Errore' | 'GiaPresente';

/** Elemento dell'anteprima: `dati` (da rimandare alla conferma così come sono) è null se in errore. */
export interface ElementoAnteprima<T = unknown> {
  righe: number[];
  stato: StatoElemento;
  errori: string[];
  descrizione: string;
  dati: T | null;
}

export interface AnteprimaImportazione<T = unknown> {
  elementi: ElementoAnteprima<T>[];
  valide: number;
  errori: number;
  giaPresenti: number;
}

export interface EsitoImportazione {
  creati: number;
}

/** Importazione delle anagrafiche da modello Excel: modello, anteprima senza effetti, conferma tutto-o-niente. */
@Injectable({ providedIn: 'root' })
export class ImportazioniService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(a: Anagrafica, azione: string) {
    return this.azienda.url(`admin/importazioni/${a}/${azione}`);
  }

  /** Scarica il modello (con il token: niente link diretto) e lo salva come `modello-{anagrafica}.xlsx`. */
  async scaricaModello(a: Anagrafica): Promise<void> {
    const r: HttpResponse<Blob> = await firstValueFrom(
      this.http.get(this.url(a, 'modello'), { observe: 'response', responseType: 'blob' }),
    );
    scaricaFile({
      blob: r.body!,
      nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), `modello-${a}.xlsx`),
    });
  }

  anteprima<T = unknown>(a: Anagrafica, file: File): Promise<AnteprimaImportazione<T>> {
    const form = new FormData();
    form.append('file', file, file.name);
    return firstValueFrom(this.http.post<AnteprimaImportazione<T>>(this.url(a, 'anteprima'), form));
  }

  conferma<T>(a: Anagrafica, elementi: T[]): Promise<EsitoImportazione> {
    return firstValueFrom(this.http.post<EsitoImportazione>(this.url(a, 'conferma'), { elementi }));
  }
}
