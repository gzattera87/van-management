import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, type FileScaricato } from './file';
import type { Pagina, QueryElenco } from './modelli';
import type { Preventivo } from './preventivi.service';

export type TipoCommessa = 'Allestimento' | 'Intervento';
export type StatoCommessa = 'DaIniziare' | 'InLavorazione' | 'Sospesa' | 'Completata' | 'Consegnata' | 'Annullata';
export type TipoVoceBudget = 'Materiale' | 'Manodopera' | 'Altro';
export type StatoFase = 'DaFare' | 'InCorso' | 'Fatta';
export type EventoRata = 'Conferma' | 'Arrivo' | 'Data';
export type MomentoFoto = 'Arrivo' | 'Lavorazione' | 'Consegna' | 'Danno';

export const ETICHETTA_STATO: Record<StatoCommessa, string> = {
  DaIniziare: 'Da iniziare',
  InLavorazione: 'In lavorazione',
  Sospesa: 'Sospesa',
  Completata: 'Completata',
  Consegnata: 'Consegnata',
  Annullata: 'Annullata',
};

export const ETICHETTA_STATO_FASE: Record<StatoFase, string> = {
  DaFare: 'Da fare',
  InCorso: 'In corso',
  Fatta: 'Fatta',
};

export const ETICHETTA_EVENTO: Record<EventoRata, string> = {
  Conferma: 'Alla conferma',
  Arrivo: 'All’arrivo del veicolo',
  Data: 'A una data',
};

export interface VoceBudget {
  id: number;
  preventivoId: number;
  tipo: TipoVoceBudget;
  articoloId: number | null;
  tipoLavorazioneId: number | null;
  descrizione: string;
  unitaMisura: string | null;
  quantita: number;
  minuti: number;
  costoUnitario: number | null;
  costo: number | null;
}

export interface Fase {
  id: number;
  tipoLavorazioneId: number | null;
  descrizione: string;
  minutiPrevisti: number;
  stato: StatoFase;
  fattaIl: string | null;
  fattaDa: string | null;
  nonPrimaDel: string | null;
  entroIl: string | null;
  dipendentePreferitoId: number | null;
  dopoFaseId: number | null;
}

/** Vincoli di pianificazione di una fase. */
export type VincoliFase = Pick<Fase, 'nonPrimaDel' | 'entroIl' | 'dipendentePreferitoId' | 'dopoFaseId'>;

export interface Acconto {
  id: number;
  descrizione: string;
  percentuale: number | null;
  importo: number;
  evento: EventoRata;
  dataPrevista: string | null;
}

export interface Variante {
  preventivoId: number;
  anno: number;
  numero: number;
  revisione: number;
  stato: string;
  oggetto: string;
  imponibile: number;
}

/** Importi, saldo e margine li calcola il server. */
export interface Commessa {
  id: number;
  anno: number;
  numero: number;
  tipo: TipoCommessa;
  stato: StatoCommessa;
  soggettoId: number;
  soggetto: string;
  veicoloId: number | null;
  veicolo: string | null;
  preventivoId: number | null;
  preventivo: string | null;
  titolo: string;
  arrivoPrevisto: string | null;
  consegnaPrevista: string | null;
  arrivatoIl: string | null;
  consegnatoIl: string | null;
  kmArrivo: number | null;
  noteInterne: string | null;
  noteOfficina: string | null;
  motivoAnnullo: string | null;
  listinoId: number | null;
  listino: string | null;
  /** Falso con un preventivo, con fatture o se annullata. */
  listinoModificabile: boolean;
  costoPreventivato: number;
  ricavoPrevisto: number;
  costoBudget: number;
  margine: number;
  costoParziale: boolean;
  vociSenzaCosto: number[];
  totaleAcconti: number;
  saldo: number;
  confermaArchiviata: boolean;
  /** Da rimandare al salvataggio: il server rifiuta se la commessa è cambiata nel frattempo. */
  xmin: number;
  voci: VoceBudget[];
  fasi: Fase[];
  acconti: Acconto[];
  varianti: Variante[];
}

export interface CommessaElenco {
  id: number;
  anno: number;
  numero: number;
  tipo: TipoCommessa;
  stato: StatoCommessa;
  titolo: string;
  soggettoId: number;
  soggetto: string;
  veicolo: string | null;
  arrivoPrevisto: string | null;
  consegnaPrevista: string | null;
  ricavoPrevisto: number;
}

export interface DatiCommessa {
  titolo: string;
  veicoloId: number | null;
  arrivoPrevisto: string | null;
  consegnaPrevista: string | null;
  arrivatoIl: string | null;
  kmArrivo: number | null;
  noteInterne: string | null;
  noteOfficina: string | null;
  listinoId: number | null;
  xmin: number;
}

export interface NuovaCommessa {
  tipo: TipoCommessa;
  preventivoId?: number | null;
  soggettoId?: number | null;
  veicoloId?: number | null;
  titolo?: string | null;
  arrivoPrevisto?: string | null;
  consegnaPrevista?: string | null;
  /** Ignorato se si apre da un preventivo: vale il suo. */
  listinoId?: number | null;
}

export interface FaseRichiesta {
  id: number | null;
  tipoLavorazioneId: number | null;
  descrizione: string;
  minutiPrevisti: number;
}

export interface AccontoRichiesta {
  descrizione: string;
  evento: EventoRata;
  percentuale: number | null;
  importo: number | null;
  dataPrevista: string | null;
}

// --- Officina: nessun importo ---

export interface FaseLavoro {
  id: number;
  descrizione: string;
  minutiPrevisti: number;
  stato: StatoFase;
  fattaIl: string | null;
  fattaDa: string | null;
}

export interface Lavoro {
  id: number;
  anno: number;
  numero: number;
  tipo: TipoCommessa;
  stato: StatoCommessa;
  titolo: string;
  cliente: string;
  veicolo: string | null;
  arrivoPrevisto: string | null;
  consegnaPrevista: string | null;
  noteOfficina: string | null;
  fasiFatte: number;
  fasiTotali: number;
}

export interface LavoroDettaglio extends Lavoro {
  fasi: FaseLavoro[];
}

export interface Foto {
  id: number;
  faseId: number | null;
  fase: string | null;
  momento: MomentoFoto;
  didascalia: string | null;
  scattataIl: string;
  autoreId: number | null;
  autore: string | null;
  /** Indirizzo firmato, oppure (archivio locale) un percorso dell'API da leggere con la sessione. */
  url: string;
  urlMiniatura: string;
  eliminabile: boolean;
}

export interface SpazioFoto {
  byte: number;
  soglia: number;
  superata: boolean;
  maggiori: { commessaId: number; anno: number; numero: number; titolo: string; byte: number }[];
}

export const etichettaCommessa = (c: { numero: number; anno: number }): string => `${c.numero}/${c.anno}`;

/** Esito 409 "Da questo preventivo è già stata aperta la commessa": l'id di quella esistente. */
export function commessaEsistente(e: unknown): number | null {
  return e instanceof HttpErrorResponse && e.status === 409 ? (e.error?.commessaId ?? null) : null;
}

/** Elenco delle fasi non fatte (409 al completamento), se l'errore è quello. */
export function fasiAperte(e: unknown): { id: number; descrizione: string }[] | null {
  return e instanceof HttpErrorResponse && e.status === 409 && e.error?.type === 'fasi-aperte'
    ? (e.error.fasi ?? [])
    : null;
}

/** Documenti del fascicolo ancora mancanti (409 alla consegna), se l'errore è quello. */
export function documentiMancanti(e: unknown): { id: number; titolo: string }[] | null {
  return e instanceof HttpErrorResponse && e.status === 409 && e.error?.type === 'documenti-mancanti'
    ? (e.error.documenti ?? [])
    : null;
}

export type DocumentoConferma = { file: FileScaricato } | { url: string };

/** Commesse dell'azienda corrente: area Gestione e area Officina. */
@Injectable({ providedIn: 'root' })
export class CommesseService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private gestione(p = ''): string {
    return this.azienda.url(`gestione/commesse${p}`);
  }
  private officina(p = ''): string {
    return this.azienda.url(`commesse${p}`);
  }

  elenco(q: QueryElenco): Promise<Pagina<CommessaElenco>> {
    return firstValueFrom(this.http.get<Pagina<CommessaElenco>>(this.gestione(), { params: parametriElenco(q) }));
  }
  delSoggetto(id: number): Promise<CommessaElenco[]> {
    return firstValueFrom(this.http.get<CommessaElenco[]>(this.azienda.url(`gestione/soggetti/${id}/commesse`)));
  }
  delVeicolo(id: number): Promise<CommessaElenco[]> {
    return firstValueFrom(this.http.get<CommessaElenco[]>(this.azienda.url(`gestione/veicoli/${id}/commesse`)));
  }
  commessa(id: number): Promise<Commessa> {
    return firstValueFrom(this.http.get<Commessa>(this.gestione(`/${id}`)));
  }
  apri(x: NuovaCommessa): Promise<Commessa> {
    return firstValueFrom(this.http.post<Commessa>(this.gestione(), x));
  }
  salva(id: number, x: DatiCommessa): Promise<Commessa> {
    return firstValueFrom(this.http.put<Commessa>(this.gestione(`/${id}`), x));
  }
  stato(
    id: number,
    stato: StatoCommessa,
    motivo: string | null,
    confermaFasi = false,
    confermaDocumenti = false,
  ): Promise<Commessa> {
    return firstValueFrom(
      this.http.post<Commessa>(this.gestione(`/${id}/stato`), { stato, motivo, confermaFasi, confermaDocumenti }),
    );
  }
  fasi(id: number, fasi: FaseRichiesta[]): Promise<Commessa> {
    return firstValueFrom(this.http.put<Commessa>(this.gestione(`/${id}/fasi`), { fasi }));
  }
  acconti(id: number, acconti: AccontoRichiesta[]): Promise<Commessa> {
    return firstValueFrom(this.http.put<Commessa>(this.gestione(`/${id}/acconti`), { acconti }));
  }
  /** Crea il preventivo di variante: si apre poi nell'editor dei preventivi. */
  variante(id: number): Promise<Preventivo> {
    return firstValueFrom(this.http.post<Preventivo>(this.gestione(`/${id}/varianti`), {}));
  }
  generaConferma(id: number): Promise<Commessa> {
    return firstValueFrom(this.http.post<Commessa>(this.gestione(`/${id}/conferma-ordine`), {}));
  }
  async conferma(id: number): Promise<DocumentoConferma> {
    const r = await firstValueFrom(
      this.http.get(this.gestione(`/${id}/conferma-ordine`), { observe: 'response', responseType: 'blob' }),
    );
    const blob = r.body!;
    if (r.headers.get('Content-Type')?.startsWith('application/json')) {
      return { url: (JSON.parse(await blob.text()) as { url: string }).url };
    }
    return { file: { blob, nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), 'Conferma.pdf') } };
  }

  // --- Officina (tutti i ruoli) ---

  lavori(): Promise<Lavoro[]> {
    return firstValueFrom(this.http.get<Lavoro[]>(this.officina()));
  }
  lavoro(id: number): Promise<LavoroDettaglio> {
    return firstValueFrom(this.http.get<LavoroDettaglio>(this.officina(`/${id}`)));
  }
  statoFase(id: number, faseId: number, stato: StatoFase): Promise<LavoroDettaglio> {
    return firstValueFrom(this.http.post<LavoroDettaglio>(this.officina(`/${id}/fasi/${faseId}/stato`), { stato }));
  }

  // --- Foto ---

  foto(id: number): Promise<Foto[]> {
    return firstValueFrom(this.http.get<Foto[]>(this.officina(`/${id}/foto`)));
  }
  caricaFoto(
    id: number,
    x: { foto: Blob; miniatura: Blob; momento: MomentoFoto; faseId: number | null; didascalia: string },
  ): Promise<unknown> {
    const corpo = new FormData();
    corpo.append('file', x.foto, 'foto.jpg');
    corpo.append('miniatura', x.miniatura, 'miniatura.jpg');
    corpo.append('momento', x.momento);
    if (x.faseId) corpo.append('faseId', String(x.faseId));
    if (x.didascalia.trim()) corpo.append('didascalia', x.didascalia.trim());
    return firstValueFrom(this.http.post(this.officina(`/${id}/foto`), corpo));
  }
  eliminaFoto(id: number, fotoId: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.officina(`/${id}/foto/${fotoId}`)));
  }
  /**
   * Indirizzo utilizzabile in un'immagine: quello firmato com'è; un percorso dell'API (archivio locale, sviluppo) si
   * legge con la sessione e diventa un indirizzo locale.
   */
  async immagine(url: string): Promise<string> {
    if (/^https?:/i.test(url)) return url;
    const base = this.azienda.url('');
    const blob = await firstValueFrom(this.http.get(`${base}${url}`, { responseType: 'blob' }));
    return URL.createObjectURL(blob);
  }
  spazioFoto(): Promise<SpazioFoto> {
    return firstValueFrom(this.http.get<SpazioFoto>(this.azienda.url('admin/impostazioni/spazio-foto')));
  }
}
