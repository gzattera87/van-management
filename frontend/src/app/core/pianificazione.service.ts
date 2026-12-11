import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { daIso, isoData, spostaGiorni } from './formati';
import {
  AssegnazioneLavoro, LavoroDaFare, LavoroDaFareInput, LavoroPianificato, LavoroPianificatoInput, Occupazione, PropostaInput,
  PropostaSimulazione, Simulazione, SpostaLavoroInput,
} from './modelli';

export interface FiltroLavori { dipendenteId?: number | null; clienteId?: number | null }
export interface FiltroVoci extends FiltroLavori { stato?: 'aperte' | 'parziali' | 'chiuse' | 'tutte' }
/** Una proposta con la sua posizione nell'elenco della simulazione, che la identifica quando la si esclude. */
export interface PropostaIndicizzata { indice: number; proposta: PropostaSimulazione }

/** Il lunedì della settimana di `s` (yyyy-MM-dd). */
export const lunediDi = (s: string) => spostaGiorni(s, -((daIso(s).getDay() + 6) % 7));

export const giorniSettimana = (lunedi: string) => Array.from({ length: 7 }, (_, n) => spostaGiorni(lunedi, n));

/** Il primo del mese di `s` (yyyy-MM-01). */
export const primoDelMese = (s: string): string => `${s.slice(0, 7)}-01`;

/** Il primo del mese spostato di `mesi`. */
export function spostaMesi(primo: string, mesi: number): string {
  const d = daIso(primo);
  return isoData(new Date(d.getFullYear(), d.getMonth() + mesi, 1));
}

/**
 * Giorni della griglia di un mese: dal lunedì della settimana del primo alla domenica della settimana dell'ultimo
 * (35 o 42 giorni, sempre entro i 62 dell'API).
 */
export function giorniMese(primo: string): string[] {
  const d = daIso(primo);
  const ultimo = isoData(new Date(d.getFullYear(), d.getMonth() + 1, 0));
  const fine = spostaGiorni(lunediDi(ultimo), 6);
  const giorni: string[] = [];
  for (let g = lunediDi(primo); g <= fine; g = spostaGiorni(g, 1)) giorni.push(g);
  return giorni;
}

export type LivelloOccupazione = 'libera' | 'parziale' | 'piena' | 'oltre';

/** Livello dell'indicatore: Piena dal 90% al 100%, Oltre sopra il 100% o con minuti su capienza 0. */
export function livelloOccupazione(pianificati: number, capienza: number): LivelloOccupazione {
  if (pianificati <= 0) return 'libera';
  if (pianificati > capienza) return 'oltre';
  return pianificati * 10 >= capienza * 9 ? 'piena' : 'parziale';
}

/** Sabato o domenica (senza lavori non mostrano l'occupazione). */
export const weekend = (s: string): boolean => [0, 6].includes(daIso(s).getDay());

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

/** Chiave di una cella dipendente × giorno. */
export const chiaveCella = (dipendenteId: number, data: string) => `${dipendenteId}|${data}`;

/** Le proposte di ogni dipendente e giorno, in ordine di giro. */
export function propostePerCella(proposte: PropostaSimulazione[]): Map<string, PropostaIndicizzata[]> {
  const celle = new Map<string, PropostaIndicizzata[]>();
  proposte.forEach((proposta, indice) => {
    const chiave = chiaveCella(proposta.dipendenteId, proposta.data);
    celle.set(chiave, [...(celle.get(chiave) ?? []), { indice, proposta }]);
  });
  for (const voci of celle.values()) voci.sort((a, b) => a.proposta.ordine - b.proposta.ordine);
  return celle;
}

/** L'occupazione della simulazione, che comprende tutte le proposte, al netto di quelle escluse. */
export function occupazioneAnteprima(s: Simulazione, esclusi: ReadonlySet<number>): Occupazione {
  const tolti = new Map<string, number>();
  s.proposte.forEach((p, indice) => {
    if (!esclusi.has(indice)) return;
    const chiave = chiaveCella(p.dipendenteId, p.data);
    tolti.set(chiave, (tolti.get(chiave) ?? 0) + p.minuti);
  });
  return {
    giorni: s.occupazione.giorni.map((g) => {
      const dipendenti = g.dipendenti.map((d) => ({
        ...d, minutiPianificati: d.minutiPianificati - (tolti.get(chiaveCella(d.dipendenteId, g.data)) ?? 0),
      }));
      return { ...g, dipendenti, minutiPianificati: dipendenti.reduce((somma, d) => somma + d.minutiPianificati, 0) };
    }),
  };
}

/** Posizione di un lavoro nella griglia: giorno e, se nota, la persona (assente nell'elenco per giorno). */
export interface PosizioneLavoro { data: string; dipendenteId?: number | null }

/** Un lavoro si trascina se non è annullato e nessun assegnato lo ha già registrato. */
export const trascinabile = (l: LavoroPianificato): boolean =>
  l.stato !== 'Annullato' && l.dipendenti.every((a) => a.interventoId == null);

/**
 * Cosa chiedere al server per portare un lavoro dall'origine alla destinazione; null se non cambia nulla o se la persona
 * di destinazione è già assegnata. Senza persona di destinazione (elenco per giorno) cambia solo la data.
 */
export function spostamento(l: LavoroPianificato, origine: PosizioneLavoro, destinazione: PosizioneLavoro): SpostaLavoroInput | null {
  const a = destinazione.dipendenteId ?? null;
  const da = origine.dipendenteId ?? null;
  const cambiaPersona = a !== null && da !== null && a !== da;
  if (cambiaPersona && l.dipendenti.some((x) => x.dipendenteId === a)) return null;
  if (!cambiaPersona && destinazione.data === l.data) return null;
  return cambiaPersona
    ? { data: destinazione.data, daDipendenteId: da, aDipendenteId: a }
    : { data: destinazione.data };
}

/** La richiesta che riporta il lavoro com'era prima di `req`. */
export function inverso(req: SpostaLavoroInput, prima: LavoroPianificato): SpostaLavoroInput {
  return req.aDipendenteId == null
    ? { data: prima.data }
    : { data: prima.data, daDipendenteId: req.aDipendenteId, aDipendenteId: req.daDipendenteId };
}

/** Il lavoro dopo lo spostamento, per l'aggiornamento ottimistico (`persona` è il nome del nuovo assegnato). */
export function applicaSpostamento(l: LavoroPianificato, req: SpostaLavoroInput, persona?: { nome: string; cognome: string }): LavoroPianificato {
  const dipendenti = req.aDipendenteId == null ? l.dipendenti : l.dipendenti.map((a) => a.dipendenteId !== req.daDipendenteId ? a
    : { ...a, dipendenteId: req.aDipendenteId!, nome: persona?.nome ?? a.nome, cognome: persona?.cognome ?? a.cognome, assente: false });
  return { ...l, data: req.data, dipendenti };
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

  /** Occupazione per giorno e dipendente; riguarda le persone, quindi senza filtro per cliente. */
  occupazione(dal: string, al: string, dipendenteId?: number | null): Promise<Occupazione> {
    const params: Record<string, string | number> = { dal, al };
    if (dipendenteId) params['dipendenteId'] = dipendenteId;
    return firstValueFrom(this.http.get<Occupazione>(this.url('/occupazione'), { params }));
  }

  crea(x: LavoroPianificatoInput) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(), x)); }
  modifica(id: number, x: LavoroPianificatoInput) { return firstValueFrom(this.http.put<LavoroPianificato>(this.url(`/${id}`), x)); }
  /** Sposta il lavoro su un'altra data e/o sostituisce un assegnato (trascinamento). */
  sposta(id: number, x: SpostaLavoroInput) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(`/${id}/sposta`), x)); }
  duplica(id: number, data: string) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(`/${id}/duplica`), { data })); }
  annulla(id: number) { return firstValueFrom(this.http.post<LavoroPianificato>(this.url(`/${id}/annulla`), {})); }
  elimina(id: number) { return firstValueFrom(this.http.delete<void>(this.url(`/${id}`))); }

  // --- Lista lavori ---

  private urlLista(p = '') { return this.azienda.url(`admin/lista-lavori${p}`); }

  voci(f: FiltroVoci = {}) {
    const params: Record<string, string | number> = { stato: f.stato ?? 'aperte' };
    if (f.clienteId) params['clienteId'] = f.clienteId;
    if (f.dipendenteId) params['dipendenteId'] = f.dipendenteId;
    return firstValueFrom(this.http.get<LavoroDaFare[]>(this.urlLista(), { params }));
  }

  voce(id: number) { return firstValueFrom(this.http.get<LavoroDaFare>(this.urlLista(`/${id}`))); }
  creaVoce(x: LavoroDaFareInput) { return firstValueFrom(this.http.post<LavoroDaFare>(this.urlLista(), x)); }
  modificaVoce(id: number, x: LavoroDaFareInput) { return firstValueFrom(this.http.put<LavoroDaFare>(this.urlLista(`/${id}`), x)); }
  chiudiVoce(id: number) { return firstValueFrom(this.http.post<LavoroDaFare>(this.urlLista(`/${id}/chiudi`), {})); }
  riapriVoce(id: number) { return firstValueFrom(this.http.post<LavoroDaFare>(this.urlLista(`/${id}/riapri`), {})); }
  eliminaVoce(id: number) { return firstValueFrom(this.http.delete<void>(this.urlLista(`/${id}`))); }

  // --- Simulazione ---

  /** Proposta per la settimana che inizia quel lunedì; non salva nulla. */
  simula(lunedi: string) { return firstValueFrom(this.http.post<Simulazione>(this.url('/simulazione'), { lunedi })); }

  /** Crea un lavoro per ogni proposta inclusa, tutto o niente. */
  confermaSimulazione(proposte: PropostaInput[]) {
    return firstValueFrom(this.http.post<LavoroPianificato[]>(this.url('/simulazione/conferma'), { proposte }));
  }

  /** Il link del calendario di quel dipendente smette subito di funzionare. */
  revocaCalendario(dipendenteId: number) {
    return firstValueFrom(this.http.delete<void>(this.azienda.url(`admin/dipendenti/${dipendenteId}/calendario`)));
  }
}
