import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { IGNORA_404 } from './errori';
import { nomeDaContentDisposition, type FileScaricato } from './file';
import type { Articolo, Pagina, QueryElenco, TipoLavorazione } from './modelli';

export type StatoPreventivo = 'Bozza' | 'Inviato' | 'Accettato' | 'Rifiutato' | 'Superato';
export type TipoRiga = 'Articolo' | 'Manodopera' | 'Libera' | 'Nota';

export interface RigaPreventivo {
  id: number;
  tipo: TipoRiga;
  articoloId: number | null;
  distintaBaseId: number | null;
  tipoLavorazioneId: number | null;
  codice: string | null;
  descrizione: string;
  unitaMisura: string | null;
  quantita: number;
  prezzoUnitario: number;
  costoUnitario: number | null;
  scontoPercento: number;
  aliquotaIvaId: number | null;
  percentualeIva: number;
  naturaIva: string | null;
  mostraComponenti: boolean;
  importo: number;
}

export interface SezionePreventivo {
  id: number;
  titolo: string | null;
  facoltativa: boolean;
  selezionata: boolean;
  importo: number;
  righe: RigaPreventivo[];
}

export interface RiepilogoIva {
  percentuale: number;
  natura: string | null;
  lordo: number;
  imponibile: number;
  iva: number;
}

/** Importi, totali e margine li calcola il server. */
export interface Preventivo {
  id: number;
  anno: number;
  numero: number;
  revisione: number;
  stato: StatoPreventivo;
  scaduto: boolean;
  rapido: boolean;
  soggettoId: number;
  soggetto: string;
  soggettoEmail: string | null;
  veicoloId: number | null;
  veicolo: string | null;
  oggetto: string;
  data: string;
  validoFino: string;
  scontoPercento: number;
  /** Altri accordi sul pagamento, a testo libero. */
  condizioniPagamento: string | null;
  condizionePagamentoId: number | null;
  condizioneDescrizione: string | null;
  modalitaPagamentoId: number | null;
  modalitaNome: string | null;
  note: string | null;
  noteInterne: string | null;
  imponibile: number;
  iva: number;
  totale: number;
  costoTotale: number;
  margine: number;
  costoParziale: boolean;
  riepilogo: RiepilogoIva[];
  inviatoIl: string | null;
  decisoIl: string | null;
  motivoRifiuto: string | null;
  /** Da rimandare al salvataggio: il server rifiuta se il preventivo è cambiato nel frattempo. */
  xmin: number;
  sezioni: SezionePreventivo[];
  revisioni: { id: number; revisione: number; stato: StatoPreventivo }[];
  /** Valorizzato: il preventivo è una variante di quella commessa (cliente e veicolo non si cambiano). */
  commessaId?: number | null;
  /** Numero della commessa, per esempio "7/2027". */
  commessa?: string | null;
  listinoId: number | null;
  listino: string | null;
  /** Invii per email, dal più recente. */
  invii?: InvioPreventivo[];
}

export interface InvioPreventivo {
  id: number;
  inviatoIl: string;
  destinatario: string;
  oggetto: string;
  inviatoDa: string | null;
}

/** Quello che la finestra di invio propone, prima di confermare. */
export interface PropostaEmail {
  destinatario: string;
  oggetto: string;
  testo: string;
  /** Nome del file PDF. */
  allegato: string;
  postaConfigurata: boolean;
}

export interface PreventivoElenco {
  id: number;
  anno: number;
  numero: number;
  revisione: number;
  stato: StatoPreventivo;
  scaduto: boolean;
  rapido: boolean;
  data: string;
  validoFino: string;
  soggettoId: number;
  soggetto: string;
  veicolo: string | null;
  oggetto: string;
  totale: number;
}

export interface RigaRichiesta {
  tipo: TipoRiga;
  id: number | null;
  articoloId: number | null;
  tipoLavorazioneId: number | null;
  distintaBaseId: number | null;
  descrizione: string | null;
  unitaMisura: string | null;
  quantita: number | null;
  prezzoUnitario: number | null;
  costoUnitario: number | null;
  scontoPercento: number;
  aliquotaIvaId: number | null;
  mostraComponenti: boolean;
}

export interface PreventivoRichiesta {
  soggettoId: number;
  oggetto: string;
  veicoloId: number | null;
  data: string | null;
  validoFino: string | null;
  rapido: boolean;
  scontoPercento: number;
  condizioniPagamento: string | null;
  note: string | null;
  noteInterne: string | null;
  listinoId: number | null;
  /** null = in creazione vale la proposta del server, in modifica resta il valore attuale. */
  condizionePagamentoId: number | null;
  modalitaPagamentoId: number | null;
  /** Le righe da articolo prendono il prezzo del listino, ignorando quello inviato. */
  ricalcolaPrezzi?: boolean;
  sezioni: {
    id: number | null;
    titolo: string | null;
    facoltativa: boolean;
    selezionata: boolean;
    righe: RigaRichiesta[];
  }[];
  xmin?: number;
}

/** I valori che una riga copia dall'articolo o dalla lavorazione scelta. */
export interface RigaProposta {
  tipo: TipoRiga;
  articoloId: number | null;
  distintaBaseId: number | null;
  tipoLavorazioneId: number | null;
  codice: string | null;
  descrizione: string;
  unitaMisura: string;
  prezzoUnitario: number;
  costoUnitario: number | null;
  aliquotaIvaId: number;
  percentualeIva: number;
  naturaIva: string | null;
}

export interface Aliquota {
  id: number;
  codice: string;
  percentuale: number;
  predefinita: boolean;
  attivo: boolean;
}

/** Il PDF: un file da salvare (bozza, archivio locale) oppure un indirizzo firmato a tempo. */
export type PdfPreventivo = { file: FileScaricato } | { url: string };

export const etichettaNumero = (p: { numero: number; anno: number; revisione: number }): string =>
  `${p.numero}/${p.anno}${p.revisione ? ` rev. ${p.revisione}` : ''}`;

/** Preventivi dell'azienda corrente. */
/** Il server rifiuta un `listinoId` vuoto: per il prezzo base non si manda. */
const perListino = (listinoId: number | null): Record<string, string> =>
  listinoId === null ? {} : { listinoId: String(listinoId) };

@Injectable({ providedIn: 'root' })
export class PreventiviService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private url(p = ''): string {
    return this.azienda.url(`gestione/preventivi${p}`);
  }
  private get<T>(url: string, params?: Record<string, string>): Promise<T> {
    return firstValueFrom(this.http.get<T>(url, { params }));
  }
  private post<T>(p: string, corpo: unknown = {}): Promise<T> {
    return firstValueFrom(this.http.post<T>(this.url(p), corpo));
  }

  elenco(q: QueryElenco): Promise<Pagina<PreventivoElenco>> {
    return this.get<Pagina<PreventivoElenco>>(this.url(), parametriElenco(q));
  }
  /** Gli ultimi preventivi di un cliente o di un veicolo, per le loro schede. */
  async collegati(filtro: { soggettoId: number } | { veicoloId: number }): Promise<PreventivoElenco[]> {
    const params: Record<string, string> = { dimensione: '50' };
    for (const [k, v] of Object.entries(filtro)) params[k] = String(v);
    return (await this.get<Pagina<PreventivoElenco>>(this.url(), params)).elementi;
  }
  preventivo(id: number): Promise<Preventivo> {
    return this.get<Preventivo>(this.url(`/${id}`));
  }
  crea(x: PreventivoRichiesta): Promise<Preventivo> {
    return this.post<Preventivo>('', x);
  }
  salva(id: number, x: PreventivoRichiesta): Promise<Preventivo> {
    return firstValueFrom(this.http.put<Preventivo>(this.url(`/${id}`), x));
  }
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`/${id}`)));
  }
  invia(id: number, xmin: number): Promise<Preventivo> {
    return this.post<Preventivo>(`/${id}/invia`, { xmin });
  }
  accetta(
    id: number,
    x: { data: string; sezioniSelezionate: number[]; confermaScaduto: boolean },
  ): Promise<Preventivo> {
    return this.post<Preventivo>(`/${id}/accetta`, x);
  }
  rifiuta(id: number, motivo: string | null): Promise<Preventivo> {
    return this.post<Preventivo>(`/${id}/rifiuta`, { motivo });
  }
  revisione(id: number): Promise<Preventivo> {
    return this.post<Preventivo>(`/${id}/revisione`);
  }
  duplica(id: number): Promise<Preventivo> {
    return this.post<Preventivo>(`/${id}/duplica`);
  }

  propostaEmail(id: number): Promise<PropostaEmail> {
    return this.get<PropostaEmail>(this.url(`/${id}/email`));
  }
  spedisci(id: number, x: { destinatario: string; oggetto: string; testo: string }): Promise<InvioPreventivo> {
    // 404 qui può voler dire che manca il PDF conservato: non è un problema di permessi.
    return firstValueFrom(
      this.http.post<InvioPreventivo>(this.url(`/${id}/email`), x, {
        context: new HttpContext().set(IGNORA_404, true),
      }),
    );
  }

  async pdf(id: number): Promise<PdfPreventivo> {
    const r = await firstValueFrom(
      this.http.get(this.url(`/${id}/pdf`), {
        observe: 'response',
        responseType: 'blob',
        context: new HttpContext().set(IGNORA_404, true),
      }),
    );
    const blob = r.body!;
    if (r.headers.get('Content-Type')?.startsWith('application/json')) {
      return { url: (JSON.parse(await blob.text()) as { url: string }).url };
    }
    const nome = nomeDaContentDisposition(r.headers.get('Content-Disposition'), 'Preventivo.pdf');
    return { file: { blob, nome } };
  }

  // --- Scelte dell'editor ---

  proposta(
    origine: { articoloId: number } | { tipoLavorazioneId: number },
    listinoId: number | null = null,
  ): Promise<RigaProposta> {
    const [[k, v]] = Object.entries(origine);
    return this.get<RigaProposta>(this.url('/riga'), { [k]: String(v), ...perListino(listinoId) });
  }
  /** Il campo `prezzo` di ogni articolo è quello del listino. */
  cercaArticoli(q: string, listinoId: number | null = null): Promise<Articolo[]> {
    return this.get<Articolo[]>(this.azienda.url('gestione/articoli/cerca'), { q, ...perListino(listinoId) });
  }
  async lavorazioni(): Promise<TipoLavorazione[]> {
    const url = this.azienda.url('gestione/tipi-lavorazione');
    return (await this.get<Pagina<TipoLavorazione>>(url, { dimensione: '200' })).elementi;
  }
  /** Anche le disattivate: una riga può averne una. */
  async aliquote(): Promise<Aliquota[]> {
    const url = this.azienda.url('gestione/aliquote-iva');
    return (await this.get<Pagina<Aliquota>>(url, { dimensione: '200', attivi: 'false' })).elementi;
  }
  /** Clienti e potenziali il cui nome contiene il testo. */
  async cercaClienti(q: string): Promise<{ id: number; nomeCompleto: string }[]> {
    const url = this.azienda.url('gestione/soggetti');
    const di = (ruolo: string) =>
      this.get<Pagina<{ id: number; nomeCompleto: string }>>(url, { ruolo, q, dimensione: '20' });
    const [clienti, potenziali] = await Promise.all([di('cliente'), di('potenziale')]);
    return [...clienti.elementi, ...potenziali.elementi].sort((a, b) =>
      a.nomeCompleto.localeCompare(b.nomeCompleto, 'it'),
    );
  }
}
