import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, type FileScaricato } from './file';
import type { Pagina, RapportoPersona } from './modelli';

export type StatoVoce = 'DaFare' | 'Richiesta' | 'Presente' | 'NonApplicabile';
export type EsitoCollaudo = 'Superato' | 'DaIntegrare' | 'Respinto';

export const ETICHETTA_STATO_VOCE: Record<StatoVoce, string> = {
  DaFare: 'Da fare',
  Richiesta: 'Richiesta',
  Presente: 'Presente',
  NonApplicabile: 'Non applicabile',
};

export const ETICHETTA_ESITO: Record<EsitoCollaudo, string> = {
  Superato: 'Superato',
  DaIntegrare: 'Da integrare',
  Respinto: 'Respinto',
};

export interface VoceModello {
  titolo: string;
  obbligatoria: boolean;
  descrizione: string | null;
  riferimento: string | null;
}

export interface ModelloElenco {
  id: number;
  nome: string;
  descrizione: string | null;
  attivo: boolean;
  /** Null = da confermare con il tecnico. */
  confermatoIl: string | null;
  numeroVoci: number;
}

export interface Modello extends Omit<ModelloElenco, 'numeroVoci'> {
  voci: VoceModello[];
}

export interface DatiModello {
  nome: string;
  descrizione: string | null;
  attivo: boolean;
  confermato: boolean;
  voci: VoceModello[];
}

export interface Allegato {
  id: number;
  fotoId: number | null;
  nomeFile: string;
  tipoContenuto: string;
  byte: number;
  /** Indirizzo firmato, oppure (archivio locale) un percorso dell'API da leggere con la sessione. */
  url: string;
}

export interface VoceFascicolo {
  id: number;
  titolo: string;
  descrizione: string | null;
  obbligatoria: boolean;
  riferimento: string | null;
  stato: StatoVoce;
  responsabileId: number | null;
  responsabile: string | null;
  entroIl: string | null;
  note: string | null;
  allegati: Allegato[];
}

export interface Fascicolo {
  id: number;
  commessaId: number;
  nomeModello: string;
  daConfermare: boolean;
  dataCollaudo: string | null;
  esito: EsitoCollaudo | null;
  protocollo: string | null;
  riservaKg: number | null;
  note: string | null;
  xmin: number;
  obbligatorie: number;
  presenti: number;
  mancanti: string[];
  voci: VoceFascicolo[];
}

export type DatiFascicolo = Pick<Fascicolo, 'dataCollaudo' | 'esito' | 'protocollo' | 'riservaKg' | 'note' | 'xmin'>;
export type DatiVoce = Pick<VoceFascicolo, 'stato' | 'responsabileId' | 'entroIl' | 'note'>;

export interface FascicoloIncompleto {
  commessaId: number;
  anno: number;
  numero: number;
  titolo: string;
  cliente: string;
  consegnaPrevista: string | null;
  esito: EsitoCollaudo | null;
  obbligatorie: number;
  presenti: number;
  mancanti: string[];
}

/** Stima del server: serve a controllare, vale la pesata. */
export interface Peso {
  pesoKg: number;
  riservaPropostaKg: number | null;
  riservaKg: number | null;
  riservaCorretta: boolean;
  /** Negativa = portata superata; null se mancano dati del veicolo. */
  portataResiduaKg: number | null;
  parziale: boolean;
  senzaPeso: string[];
  datiMancanti: string[];
  veicoloId: number | null;
}

export interface NomeDipendente {
  id: number;
  nome: string;
  cognome: string;
  rapporto: RapportoPersona;
}

/** Fascicolo di collaudo, modelli e peso dell'allestimento dell'azienda corrente. */
@Injectable({ providedIn: 'root' })
export class FascicoloService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(commessaId: number, p = ''): string {
    return this.azienda.url(`gestione/commesse/${commessaId}/fascicolo${p}`);
  }

  /** Null se la commessa non ha ancora un fascicolo. */
  fascicolo(id: number): Promise<Fascicolo | null> {
    return firstValueFrom(this.http.get<Fascicolo | null>(this.url(id)));
  }
  crea(id: number, modelloId: number): Promise<Fascicolo> {
    return firstValueFrom(this.http.post<Fascicolo>(this.url(id), { modelloId }));
  }
  salva(id: number, x: DatiFascicolo): Promise<Fascicolo> {
    return firstValueFrom(this.http.put<Fascicolo>(this.url(id), x));
  }
  aggiungiVoce(id: number, titolo: string, obbligatoria: boolean): Promise<Fascicolo> {
    return firstValueFrom(this.http.post<Fascicolo>(this.url(id, '/voci'), { titolo, obbligatoria }));
  }
  salvaVoce(id: number, voceId: number, x: DatiVoce): Promise<Fascicolo> {
    return firstValueFrom(this.http.put<Fascicolo>(this.url(id, `/voci/${voceId}`), x));
  }
  allega(id: number, voceId: number, x: { file: File } | { fotoId: number }): Promise<Fascicolo> {
    const corpo = new FormData();
    if ('file' in x) corpo.append('file', x.file, x.file.name);
    else corpo.append('fotoId', String(x.fotoId));
    return firstValueFrom(this.http.post<Fascicolo>(this.url(id, `/voci/${voceId}/allegati`), corpo));
  }
  eliminaAllegato(id: number, voceId: number, allegatoId: number): Promise<Fascicolo> {
    return firstValueFrom(this.http.delete<Fascicolo>(this.url(id, `/voci/${voceId}/allegati/${allegatoId}`)));
  }
  /** Un percorso dell'API (archivio locale) letto con la sessione. */
  file(url: string, nome: string): Promise<FileScaricato> {
    return this.scarica(this.azienda.url(`gestione/${url}`), nome);
  }
  zip(id: number): Promise<FileScaricato> {
    return this.scarica(this.url(id, '/zip'), 'Fascicolo.zip');
  }
  private async scarica(url: string, nome: string): Promise<FileScaricato> {
    const r = await firstValueFrom(this.http.get(url, { observe: 'response', responseType: 'blob' }));
    return { blob: r.body!, nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), nome) };
  }

  incompleti(): Promise<FascicoloIncompleto[]> {
    return firstValueFrom(this.http.get<FascicoloIncompleto[]>(this.azienda.url('gestione/fascicoli/incompleti')));
  }
  peso(di: 'commesse' | 'preventivi', id: number): Promise<Peso> {
    return firstValueFrom(this.http.get<Peso>(this.azienda.url(`gestione/${di}/${id}/peso`)));
  }
  dipendenti(): Promise<NomeDipendente[]> {
    return firstValueFrom(this.http.get<NomeDipendente[]>(this.azienda.url('gestione/dipendenti/nomi')));
  }

  // --- Modelli: li modifica l'Amministratore ---

  async modelli(disattivati = false): Promise<ModelloElenco[]> {
    const params: Record<string, string> = { pagina: '1', dimensione: '100' };
    if (disattivati) params['attivi'] = 'false';
    const r = await firstValueFrom(
      this.http.get<Pagina<ModelloElenco>>(this.azienda.url('gestione/modelli-fascicolo'), { params }),
    );
    return r.elementi;
  }
  modello(id: number): Promise<Modello> {
    return firstValueFrom(this.http.get<Modello>(this.azienda.url(`gestione/modelli-fascicolo/${id}`)));
  }
  salvaModello(x: DatiModello, id: number | null): Promise<Modello> {
    const url = this.azienda.url(`admin/modelli-fascicolo${id ? `/${id}` : ''}`);
    return firstValueFrom(id ? this.http.put<Modello>(url, x) : this.http.post<Modello>(url, x));
  }
  eliminaModello(id: number): Promise<unknown> {
    return firstValueFrom(this.http.delete(this.azienda.url(`admin/modelli-fascicolo/${id}`)));
  }
}
