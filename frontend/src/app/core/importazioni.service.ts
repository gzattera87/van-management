import type { HttpResponse } from '@angular/common/http';
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, scaricaFile } from './file';

/** Anagrafiche importabili da Excel (segmento della rotta dell'API). */
export type Anagrafica =
  | 'dipendenti'
  | 'unita-misura'
  | 'articoli'
  | 'clienti'
  | 'fornitori'
  | 'categorie'
  | 'tipi-lavorazione'
  | 'aliquote-iva'
  | 'giacenze';

interface InfoAnagrafica {
  titolo: string;
  plurale: string;
  singolare: string;
  /** Le crea solo l'Amministratore, quindi solo lui le importa. */
  soloAmministratore?: boolean;
  /** Cosa sapere prima di preparare il file. */
  nota?: string;
}

export const ANAGRAFICHE: Record<Anagrafica, InfoAnagrafica> = {
  dipendenti: {
    titolo: 'dipendenti',
    plurale: 'dipendenti importati',
    singolare: 'dipendente importato',
    soloAmministratore: true,
  },
  'unita-misura': {
    titolo: 'unità di misura',
    plurale: 'unità di misura importate',
    singolare: 'unità di misura importata',
  },
  articoli: {
    titolo: 'articoli',
    plurale: 'articoli importati',
    singolare: 'articolo importato',
    nota: "Il codice viene assegnato alla conferma: importa prima le categorie. Ricaricando lo stesso file gli articoli si creano un'altra volta.",
  },
  clienti: { titolo: 'clienti', plurale: 'clienti importati', singolare: 'cliente importato' },
  fornitori: { titolo: 'fornitori', plurale: 'fornitori importati', singolare: 'fornitore importato' },
  categorie: {
    titolo: 'categorie di articolo',
    plurale: 'categorie importate',
    singolare: 'categoria importata',
    nota: "Ogni categoria e sottocategoria ha il suo prefisso, che diventa l'inizio del codice degli articoli.",
  },
  'tipi-lavorazione': {
    titolo: 'tipi di lavorazione',
    plurale: 'tipi di lavorazione importati',
    singolare: 'tipo di lavorazione importato',
    soloAmministratore: true,
  },
  'aliquote-iva': {
    titolo: 'aliquote IVA',
    plurale: 'aliquote IVA importate',
    singolare: 'aliquota IVA importata',
    soloAmministratore: true,
  },
  giacenze: { titolo: 'inventario', plurale: 'quantità registrate', singolare: 'quantità registrata' },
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
  /** Effetto della conferma da segnalare, es. una categoria che verrà creata. */
  avviso?: string | null;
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
    return this.azienda.url(`gestione/importazioni/${a}/${azione}`);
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
