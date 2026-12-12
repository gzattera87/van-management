import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { durata } from './formati';
import { Assenza, AssenzaInput, ProspettoOre, TipoAssenza } from './modelli';
import { FileScaricato, nomeDaContentDisposition } from './periodi.service';

/** Colore di ogni tipo di assenza (card in Oggi, calendario dello Storico, prospetto ore). */
export const COLORI_ASSENZA: Record<TipoAssenza, string> = {
  Ferie: '#0277bd',
  Permesso: '#7b1fa2',
  Malattia: '#c62828',
  Maltempo: '#546e7a',
  Infortunio: '#ef6c00',
  Altro: '#6d4c41',
};

/** Sigla per le celle strette del prospetto. */
export const SIGLE_ASSENZA: Record<TipoAssenza, string> = {
  Ferie: 'F', Permesso: 'P', Malattia: 'M', Maltempo: 'T', Infortunio: 'I', Altro: 'A',
};

/** "Maltempo · giornata intera", "Permesso · 2 h". */
export function descriviAssenza(a: Pick<Assenza, 'tipo' | 'giornataIntera' | 'minuti'>): string {
  return `${a.tipo} · ${a.giornataIntera ? 'giornata intera' : durata(a.minuti ?? 0)}`;
}

/** Conferma dopo il salvataggio: "3 giorni di ferie registrati", "Maltempo · giornata intera registrata". */
export function messaggioAssenzeSalvate(dato: Assenza[] | Assenza | void): string {
  const salvate = Array.isArray(dato) ? dato : dato ? [dato] : [];
  if (salvate.length > 1) return `${salvate.length} giorni di ${salvate[0].tipo.toLowerCase()} registrati`;
  return salvate.length ? `${descriviAssenza(salvate[0])} registrata` : 'Assenza registrata';
}

/** Ore decimali con la virgola, senza zeri inutili: 90 → "1,5", 0 → "". */
export function oreDecimali(minuti: number): string {
  if (!minuti) return '';
  return (Math.round((minuti / 60) * 100) / 100).toLocaleString('it-IT', { maximumFractionDigits: 2 });
}

/** Le proprie assenze (schede Oggi e Storico). */
@Injectable({ providedIn: 'root' })
export class AssenzeService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(p = '') { return this.azienda.url(`assenze${p}`); }

  /** Assenze dal giorno `dal` al giorno `al` compresi (al massimo 62 giorni). */
  elenco(dal: string, al = dal) { return firstValueFrom(this.http.get<Assenza[]>(this.url(), { params: { dal, al } })); }
  /** Con `al` crea un'assenza per ogni giorno lavorativo dell'intervallo. */
  crea(x: AssenzaInput) { return firstValueFrom(this.http.post<Assenza[]>(this.url(), x)); }
  modifica(id: number, x: AssenzaInput) { return firstValueFrom(this.http.put<Assenza>(this.url(`/${id}`), x)); }
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }
}

/** Assenze di qualunque dipendente (area amministrativa e scheda Oggi dell'Amministratore). */
@Injectable({ providedIn: 'root' })
export class AdminAssenzeService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(p = '') { return this.azienda.url(`admin/assenze${p}`); }

  /** Assenze di un dipendente dal giorno `dal` al giorno `al` compresi. */
  elenco(dal: string, al: string, dipendenteId: number) {
    return firstValueFrom(this.http.get<Assenza[]>(this.url(), { params: { dal, al, dipendenteId } }));
  }
  /** `dipendenteId` obbligatorio: l'assenza è di quel dipendente. */
  crea(x: AssenzaInput & { dipendenteId: number }) { return firstValueFrom(this.http.post<Assenza[]>(this.url(), x)); }
  /** Senza `dipendenteId`: la persona dell'assenza non cambia. */
  modifica(id: number, x: Omit<AssenzaInput, 'dipendenteId'>) { return firstValueFrom(this.http.put<Assenza>(this.url(`/${id}`), x)); }
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }
}

/** Prospetto ore del mese per le paghe (area amministrativa). */
@Injectable({ providedIn: 'root' })
export class ProspettoOreService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(p = '') { return this.azienda.url(`admin/prospetto-ore${p}`); }

  leggi(anno: number, mese: number) { return firstValueFrom(this.http.get<ProspettoOre>(this.url(), { params: { anno, mese } })); }

  async excel(anno: number, mese: number): Promise<FileScaricato> {
    const r: HttpResponse<Blob> = await firstValueFrom(
      this.http.get(this.url('/excel'), { params: { anno, mese }, observe: 'response', responseType: 'blob' }));
    return {
      blob: r.body!,
      nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), `Ore_${anno}-${String(mese).padStart(2, '0')}.xlsx`),
    };
  }
}
