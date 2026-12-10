import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { daIso, spostaGiorni } from './formati';
import { AssegnazioneLavoro, LavoroPianificato, LavoroPianificatoInput } from './modelli';

export interface FiltroLavori { dipendenteId?: number | null; clienteId?: number | null }

/** Il lunedì della settimana di `s` (yyyy-MM-dd). */
export const lunediDi = (s: string) => spostaGiorni(s, -((daIso(s).getDay() + 6) % 7));

export const giorniSettimana = (lunedi: string) => Array.from({ length: 7 }, (_, n) => spostaGiorni(lunedi, n));

export const perGiorno = (lavori: LavoroPianificato[], giorni: string[]) =>
  giorni.map((data) => ({ data, lavori: lavori.filter((l) => l.data === data) }));

export interface PersonaGriglia { dipendenteId: number; nome: string; cognome: string }
export interface VoceGriglia { lavoro: LavoroPianificato; assegnazione: AssegnazioneLavoro }

/**
 * Righe della griglia dipendenti × giorni: le persone indicate più quelle che compaiono nei lavori (es. disattivate),
 * in ordine di cognome. Con `solo` resta la riga di quel dipendente.
 */
export function perDipendente(lavori: LavoroPianificato[], persone: PersonaGriglia[], giorni: string[], solo: number | null = null) {
  const tutte = new Map(persone.map((p) => [p.dipendenteId, p]));
  for (const a of lavori.flatMap((l) => l.dipendenti)) if (!tutte.has(a.dipendenteId)) tutte.set(a.dipendenteId, a);
  return [...tutte.values()]
    .filter((p) => solo === null || p.dipendenteId === solo)
    .sort((a, b) => a.cognome.localeCompare(b.cognome, 'it') || a.nome.localeCompare(b.nome, 'it'))
    .map((persona) => ({
      persona,
      celle: giorni.map((data) => ({
        data,
        voci: lavori.filter((l) => l.data === data).flatMap((lavoro): VoceGriglia[] => {
          const assegnazione = lavoro.dipendenti.find((a) => a.dipendenteId === persona.dipendenteId);
          return assegnazione ? [{ lavoro, assegnazione }] : [];
        }),
      })),
    }));
}

/** Lavori pianificati dell'azienda corrente (area amministrativa). */
@Injectable({ providedIn: 'root' })
export class PianificazioneService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(p = '') { return this.azienda.url(`admin/lavori-pianificati${p}`); }

  elenco(dal: string, al: string, f: FiltroLavori = {}) {
    const params: Record<string, string | number> = { dal, al };
    if (f.dipendenteId) params['dipendenteId'] = f.dipendenteId;
    if (f.clienteId) params['clienteId'] = f.clienteId;
    return firstValueFrom(this.http.get<LavoroPianificato[]>(this.url(), { params }));
  }

  crea(x: LavoroPianificatoInput) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(), x)); }
  modifica(id: number, x: LavoroPianificatoInput) { return firstValueFrom(this.http.put<LavoroPianificato>(this.url(`/${id}`), x)); }
  duplica(id: number, data: string) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(`/${id}/duplica`), { data })); }
  annulla(id: number) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(`/${id}/annulla`), {})); }
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }

  /** Il link del calendario di quel dipendente smette subito di funzionare. */
  revocaCalendario(dipendenteId: number) {
    return firstValueFrom(this.http.delete<void>(this.azienda.url(`admin/dipendenti/${dipendenteId}/calendario`)));
  }
}
