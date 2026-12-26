import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { CodaService, rifiutato } from './coda.service';
import type { StatoCommessa, StatoFase } from './commesse.service';
import { ConnessioneService } from './connessione.service';

export type TipoAssenza = 'Ferie' | 'Permesso' | 'Malattia' | 'Infortunio' | 'Altro';
export type StatoPeriodo = 'Aperto' | 'InVerifica' | 'Chiuso';
export type TipoAnomalia = 'GiornoSenzaOre' | 'GiornataLunga' | 'OreSuAssenza' | 'AttivitaInterneElevate' | 'CostoMancante';

export const ETICHETTA_ASSENZA: Record<TipoAssenza, string> = {
  Ferie: 'Ferie',
  Permesso: 'Permesso',
  Malattia: 'Malattia',
  Infortunio: 'Infortunio',
  Altro: 'Altro',
};

/** L'assenza di un collaboratore: è sempre di tipo Altro. */
export const ETICHETTA_INDISPONIBILE = 'Indisponibile';

export const ETICHETTA_PERIODO: Record<StatoPeriodo, string> = {
  Aperto: 'Aperto',
  InVerifica: 'In verifica',
  Chiuso: 'Chiuso',
};

/** Durate proposte dal modulo di registrazione, in minuti: 30 min, 1, 2, 4, 8 ore. */
export const DURATE_RAPIDE = [30, 60, 120, 240, 480];
/** Più di così in un giorno il server rifiuta; oltre le 10 ore avvisa. */
export const MINUTI_MASSIMI_GIORNO = 16 * 60;

/** Ore registrate, come le restituisce il server: nessun costo. */
export interface OreRegistrata {
  id: number;
  dipendenteId: number;
  dipendenteNome: string;
  data: string;
  commessaId: number | null;
  commessaAnno: number | null;
  commessaNumero: number | null;
  commessaTitolo: string | null;
  faseId: number | null;
  faseDescrizione: string | null;
  tipoLavorazioneId: number | null;
  tipoLavorazioneNome: string | null;
  minuti: number;
  note: string | null;
  chiaveClient: string | null;
  avvisi: string[];
}

/** Ore da registrare. `chiaveClient` è generata sul dispositivo: un reinvio non crea un doppione. */
export interface OreInput {
  dipendenteId?: number | null;
  data: string;
  commessaId: number | null;
  faseId: number | null;
  tipoLavorazioneId: number | null;
  minuti: number;
  note: string | null;
  chiaveClient: string;
  /** Il lavoro pianificato da cui parte la registrazione. */
  lavoroPianificatoId?: number | null;
}

export interface FasePerOre {
  id: number;
  descrizione: string;
  stato: StatoFase;
}

export interface CommessaPerOre {
  id: number;
  anno: number;
  numero: number;
  titolo: string;
  cliente: string;
  veicolo: string | null;
  stato: StatoCommessa;
  fasi: FasePerOre[];
}

export interface ElencoPerOre {
  passoMinuti: number;
  commesse: CommessaPerOre[];
}

export interface Assenza {
  id: number;
  dipendenteId: number;
  dipendenteNome: string;
  data: string;
  tipo: TipoAssenza;
  giornataIntera: boolean;
  minuti: number | null;
  note: string | null;
}

export interface AssenzaInput {
  dal: string;
  al: string | null;
  tipo: TipoAssenza;
  giornataIntera: boolean;
  minuti: number | null;
  note: string | null;
}

/** "1 h 30", "45 min", "2 h". */
export function formatoMinuti(minuti: number): string {
  const h = Math.floor(minuti / 60);
  const m = minuti % 60;
  if (h === 0) return `${m} min`;
  return m === 0 ? `${h} h` : `${h} h ${String(m).padStart(2, '0')}`;
}

/** "7/2027 · Camper Rossi", oppure "Attività interna" se le ore non hanno commessa. */
export const etichettaCommessaOre = (o: Pick<OreRegistrata, 'commessaAnno' | 'commessaNumero' | 'commessaTitolo'>) =>
  o.commessaNumero === null ? 'Attività interna' : `${o.commessaNumero}/${o.commessaAnno} · ${o.commessaTitolo ?? ''}`;

/** Ore e assenze dell'utente, sempre nell'azienda corrente. Le scritture senza rete passano da `CodaService`. */
@Injectable({ providedIn: 'root' })
export class OreService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly coda = inject(CodaService);
  private readonly connessione = inject(ConnessioneService);

  private url(percorso: string): string {
    return this.azienda.url(percorso);
  }

  commesse(): Promise<ElencoPerOre> {
    return firstValueFrom(this.http.get<ElencoPerOre>(this.url('ore/commesse')));
  }

  ore(dal: string, al: string): Promise<OreRegistrata[]> {
    return firstValueFrom(this.http.get<OreRegistrata[]>(this.url('ore'), { params: new HttpParams({ fromObject: { dal, al } }) }));
  }

  registra(input: OreInput): Promise<OreRegistrata> {
    return firstValueFrom(this.http.post<OreRegistrata>(this.url('ore'), input));
  }

  /**
   * Registra le ore: online le invia subito; senza rete, o con la rete che cade a metà, le mette in coda sul dispositivo
   * con la stessa chiave (il server non ne crea due). Un rifiuto del server (4xx) risale a chi chiama.
   */
  async registraODifferisci(input: OreInput): Promise<{ inviata: OreRegistrata } | { accodata: true }> {
    if (this.connessione.online()) {
      try {
        return { inviata: await this.registra(input) };
      } catch (e) {
        if (rifiutato(e)) throw e;
      }
    }
    await this.coda.accodaOre(input);
    return { accodata: true };
  }

  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`ore/${id}`)));
  }

  assenze(dal: string, al: string): Promise<Assenza[]> {
    return firstValueFrom(this.http.get<Assenza[]>(this.url('assenze'), { params: new HttpParams({ fromObject: { dal, al } }) }));
  }

  creaAssenza(input: AssenzaInput): Promise<Assenza[]> {
    return firstValueFrom(this.http.post<Assenza[]>(this.url('assenze'), input));
  }

  eliminaAssenza(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`assenze/${id}`)));
  }
}
