import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import type { StatoCommessa } from './commesse.service';
import { isoData } from './formati';

/** Riferimenti a fase e commessa comuni a lavori, fasi da pianificare e proposte. */
export interface RifFase {
  faseId: number;
  fase: string;
  commessaId: number;
  commessaAnno: number;
  commessaNumero: number;
  commessaTitolo: string;
  veicolo: string | null;
}

export interface LavoroPianificato extends RifFase {
  id: number;
  dipendenteId: number;
  dipendenteNome: string;
  data: string;
  oraInizio: string | null;
  minuti: number;
  note: string | null;
  registrati: number;
  xmin: number;
}

export interface LavoroInput {
  faseId: number;
  dipendenteId: number;
  data: string;
  minuti: number;
  oraInizio: string | null;
  note: string | null;
  xmin: number;
}

export interface FaseDaPianificare extends RifFase {
  statoCommessa: StatoCommessa;
  minutiPrevisti: number;
  registrati: number;
  pianificati: number;
  residui: number;
  scadenza: string | null;
  scaduta: boolean;
  inizio: string | null;
  dipendentePreferitoId: number | null;
  dopoFaseId: number | null;
}

export interface Persona {
  id: number;
  nome: string;
  collaboratore: boolean;
}

/** "Paolo Neri (collaboratore)". */
export const etichettaPersona = (p: Persona): string => (p.collaboratore ? `${p.nome} (collaboratore)` : p.nome);

export interface OccupazionePersona {
  dipendenteId: number;
  capienza: number;
  pianificati: number;
  /** Minuti di assenza: il tipo non arriva qui. */
  assenza: number;
}

export interface Occupazione {
  passoMinuti: number;
  persone: Persona[];
  giorni: { data: string; lavorativo: boolean; persone: OccupazionePersona[] }[];
}

export interface Posti {
  /** null: l'azienda non indica quanti veicoli ospita e il controllo non compare. */
  posti: number | null;
  giorni: { data: string; occupati: number; superato: boolean }[];
  veicoli: {
    commessaId: number;
    anno: number;
    numero: number;
    titolo: string;
    veicolo: string | null;
    dal: string;
    al: string;
  }[];
  daCompletare: {
    commessaId: number;
    anno: number;
    numero: number;
    titolo: string;
    mancaArrivo: boolean;
    mancaConsegna: boolean;
  }[];
}

export type Segnalazione = 'Scaduta' | 'NonAlPreferito';
export type MotivoNonCollocata =
  | 'CapienzaInsufficiente'
  | 'CapienzaInsufficienteEntroScadenza'
  | 'InizioDopoLaSettimana'
  | 'FasePrecedenteNonPianificata'
  | 'VeicoloSenzaDataDiArrivo';

export const ETICHETTA_SEGNALAZIONE: Record<Segnalazione, string> = {
  Scaduta: 'Scaduta',
  NonAlPreferito: 'Non al preferito',
};

export const ETICHETTA_MOTIVO: Record<MotivoNonCollocata, string> = {
  CapienzaInsufficiente: 'Capienza insufficiente',
  CapienzaInsufficienteEntroScadenza: 'Capienza insufficiente entro la scadenza',
  InizioDopoLaSettimana: 'Inizio dopo la settimana',
  FasePrecedenteNonPianificata: 'La fase precedente non è pianificata',
  VeicoloSenzaDataDiArrivo: 'Veicolo senza data di arrivo',
};

export interface Proposta extends RifFase {
  data: string;
  dipendenteId: number;
  minuti: number;
  segnalazioni: Segnalazione[];
}

export interface Simulazione {
  dal: string;
  al: string;
  proposte: Proposta[];
  nonCollocate: (RifFase & { minuti: number; motivo: MotivoNonCollocata })[];
}

/** Data a mezzogiorno: i cambi d'ora non spostano il giorno. */
export function daIso(s: string): Date {
  const [a, m, g] = s.split('-').map(Number);
  return new Date(a, m - 1, g, 12);
}

export function spostaGiorni(s: string, giorni: number): string {
  const d = daIso(s);
  d.setDate(d.getDate() + giorni);
  return isoData(d);
}

export function lunediDi(s: string): string {
  return spostaGiorni(s, -((daIso(s).getDay() + 6) % 7));
}

export const giorniSettimana = (lunedi: string): string[] =>
  Array.from({ length: 7 }, (_, i) => spostaGiorni(lunedi, i));

/** Primo del mese, spostato di `mesi`. */
export function primoDelMese(s: string, mesi = 0): string {
  const d = daIso(s);
  return isoData(new Date(d.getFullYear(), d.getMonth() + mesi, 1, 12));
}

/** Le settimane intere (lunedì–domenica) che coprono il mese. */
export function giorniMese(primo: string): string[] {
  const ultimo = spostaGiorni(primoDelMese(primo, 1), -1);
  const giorni: string[] = [];
  for (let g = lunediDi(primo); g <= spostaGiorni(lunediDi(ultimo), 6); g = spostaGiorni(g, 1)) giorni.push(g);
  return giorni;
}

const formatoGiorno = new Intl.DateTimeFormat('it-IT', { weekday: 'short', day: 'numeric', month: 'numeric' });
export const etichettaGiorno = (s: string): string => formatoGiorno.format(daIso(s));
const formatoMese = new Intl.DateTimeFormat('it-IT', { month: 'long', year: 'numeric' });
export const etichettaMese = (s: string): string => formatoMese.format(daIso(s));

export const etichettaLavoro = (l: Pick<RifFase, 'commessaAnno' | 'commessaNumero' | 'commessaTitolo'>): string =>
  `${l.commessaNumero}/${l.commessaAnno} · ${l.commessaTitolo}`;

/** Pianificazione (Amministratore e Ufficio). */
@Injectable({ providedIn: 'root' })
export class PianificazioneService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(percorso = ''): string {
    return this.azienda.url(`gestione/pianificazione${percorso}`);
  }

  private intervallo<T>(percorso: string, dal: string, al: string): Promise<T> {
    return firstValueFrom(
      this.http.get<T>(this.url(percorso), { params: new HttpParams({ fromObject: { dal, al } }) }),
    );
  }

  lavori(dal: string, al: string): Promise<LavoroPianificato[]> {
    return this.intervallo('', dal, al);
  }

  occupazione(dal: string, al: string): Promise<Occupazione> {
    return this.intervallo('/occupazione', dal, al);
  }

  posti(dal: string, al: string): Promise<Posti> {
    return this.intervallo('/posti', dal, al);
  }

  daPianificare(): Promise<FaseDaPianificare[]> {
    return firstValueFrom(this.http.get<FaseDaPianificare[]>(this.url('/da-pianificare')));
  }

  crea(input: LavoroInput): Promise<LavoroPianificato> {
    return firstValueFrom(this.http.post<LavoroPianificato>(this.url(), input));
  }

  salva(id: number, input: LavoroInput): Promise<LavoroPianificato> {
    return firstValueFrom(this.http.put<LavoroPianificato>(this.url(`/${id}`), input));
  }

  sposta(l: LavoroPianificato, data: string, dipendenteId: number): Promise<LavoroPianificato> {
    return firstValueFrom(
      this.http.post<LavoroPianificato>(this.url(`/${l.id}/sposta`), { data, dipendenteId, xmin: l.xmin }),
    );
  }

  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`/${id}`)));
  }

  simula(lunedi: string): Promise<Simulazione> {
    return firstValueFrom(this.http.post<Simulazione>(this.url('/simula'), { lunedi }));
  }

  conferma(proposte: Proposta[]): Promise<{ creati: number }> {
    return firstValueFrom(
      this.http.post<{ creati: number }>(this.url('/conferma'), {
        proposte: proposte.map(({ faseId, dipendenteId, data, minuti }) => ({ faseId, dipendenteId, data, minuti })),
      }),
    );
  }
}
