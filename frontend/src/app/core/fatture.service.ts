import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { parametriElenco } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { nomeDaContentDisposition, type FileScaricato } from './file';
import type { Pagina, QueryElenco } from './modelli';

export type TipoFattura = 'Fattura' | 'Acconto' | 'NotaCredito';
export type StatoFattura = 'Bozza' | 'Emessa' | 'Caricata' | 'Scartata';
export type TipoRigaFattura = 'Normale' | 'Sconto' | 'StornoAcconto' | 'Descrittiva';

export const ETICHETTA_TIPO_FATTURA: Record<TipoFattura, string> = {
  Fattura: 'Fattura',
  Acconto: 'Fattura di acconto',
  NotaCredito: 'Nota di credito',
};

export const ETICHETTA_STATO_FATTURA: Record<StatoFattura, string> = {
  Bozza: 'Bozza',
  Emessa: 'Emessa, da caricare',
  Caricata: 'Caricata sul portale',
  Scartata: 'Scartata',
};

export interface FatturaElenco {
  id: number;
  tipo: TipoFattura;
  stato: StatoFattura;
  anno: number;
  numero: number | null;
  numeroStampato: string | null;
  data: string;
  soggettoId: number;
  cliente: string;
  commessaId: number | null;
  imponibile: number;
  iva: number;
  totale: number;
}

export interface TotaliElenco {
  imponibile: number;
  iva: number;
  totale: number;
}

export interface PaginaFatture extends Pagina<FatturaElenco> {
  /** Al netto delle note di credito. */
  totali: TotaliElenco;
}

export interface RigaFattura {
  id: number;
  tipo: TipoRigaFattura;
  descrizione: string;
  unitaMisura: string | null;
  quantita: number;
  prezzoUnitario: number;
  scontoPercento: number;
  aliquotaIvaId: number | null;
  percentualeIva: number;
  naturaIva: string | null;
  riferimentoNormativo: string | null;
  importo: number;
  fatturaAccontoId: number | null;
  articoloId: number | null;
}

export interface Scadenza {
  id: number;
  data: string;
  importo: number;
  /** Quanto già incassato; negativo per una nota di credito rimborsata o compensata. */
  pagato: number;
}

export interface RiepilogoIvaFattura {
  percentuale: number;
  natura: string | null;
  imponibile: number;
  iva: number;
}

export interface FatturaCollegata {
  id: number;
  numeroStampato: string | null;
  data: string;
  tipo: TipoFattura;
  totale: number;
}

export interface Cliente {
  forma: 'Privato' | 'Azienda' | 'Ente';
  denominazione: string | null;
  nome: string | null;
  cognome: string | null;
  idPaese: string;
  partitaIva: string | null;
  codiceFiscale: string | null;
  codiceSdi: string | null;
  pec: string | null;
  via: string | null;
  cap: string | null;
  comune: string | null;
  provincia: string | null;
}

export interface Fattura {
  id: number;
  tipo: TipoFattura;
  stato: StatoFattura;
  anno: number;
  numero: number | null;
  numeroStampato: string | null;
  data: string;
  soggettoId: number;
  nomeCliente: string;
  cliente: Cliente;
  commessaId: number | null;
  commessa: string | null;
  fatturaOrigineId: number | null;
  causale: string | null;
  note: string | null;
  /** Codice della fattura elettronica, copiato dalla modalità. */
  modalitaPagamento: string;
  condizionePagamentoId: number | null;
  condizioneDescrizione: string | null;
  modalitaPagamentoId: number | null;
  modalitaNome: string | null;
  bolloVirtuale: boolean;
  bolloSuggerito: boolean;
  imponibile: number;
  iva: number;
  totale: number;
  riepilogo: RiepilogoIvaFattura[];
  nomeFile: string | null;
  emessaIl: string | null;
  caricataIl: string | null;
  motivoScarto: string | null;
  modificabile: boolean;
  righeModificabili: boolean;
  listinoId: number | null;
  listino: string | null;
  /** Solo nelle bozze libere o a consuntivo. */
  listinoModificabile: boolean;
  righe: RigaFattura[];
  scadenze: Scadenza[];
  /** Solo nelle bozze: le calcola il server dalla condizione, a ogni lettura. */
  scadenzeProposte: { data: string; importo: number }[];
  noteCredito: FatturaCollegata[];
  origine: FatturaCollegata | null;
  acconti: FatturaCollegata[];
  /** Da rimandare al salvataggio: il server rifiuta se la fattura è cambiata nel frattempo. */
  xmin: number;
}

/** Riga di una fattura libera: gli importi li calcola il server. */
export interface RigaRichiesta {
  tipo: 'Normale' | 'Descrittiva';
  articoloId?: number | null;
  descrizione: string;
  unitaMisura: string | null;
  quantita: number | null;
  prezzoUnitario: number | null;
  scontoPercento: number;
  aliquotaIvaId: number | null;
}

export interface DatiFattura {
  soggettoId: number | null;
  data: string | null;
  causale: string | null;
  note: string | null;
  /** null = in creazione vale la proposta del server, in modifica resta il valore attuale. */
  condizionePagamentoId: number | null;
  modalitaPagamentoId: number | null;
  bolloVirtuale: boolean;
  righe: RigaRichiesta[] | null;
  listinoId: number | null;
  /** Le righe da articolo prendono il prezzo del listino, ignorando quello inviato. */
  ricalcolaPrezzi?: boolean;
  xmin: number;
}

export interface DaCaricare {
  id: number;
  numeroStampato: string | null;
  data: string;
  cliente: string;
  totale: number;
  emessaIl: string;
  giorni: number;
  inRitardo: boolean;
}

export interface QuotaIva {
  percentuale: number;
  natura: string | null;
  imponibile: number;
}

export interface RataFatturazione {
  id: number;
  descrizione: string;
  importo: number;
  dataPrevista: string | null;
}

/** Quanto è fatturato di una commessa e quanto resta, IVA esclusa. */
export interface FatturazioneCommessa {
  imponibile: number;
  iva: number;
  totale: number;
  fatturato: number;
  residuo: number;
  residuoPerAliquota: QuotaIva[];
  rate: RataFatturazione[];
  fatture: FatturaElenco[];
  puoiFatturare: boolean;
  motivo: string | null;
}

export interface NumerazioneFatture {
  anno: number;
  ultimoNumero: number;
  /** Falso dopo la prima emissione dell'anno. */
  modificabile: boolean;
}

export type DocumentoFattura = { file: FileScaricato } | { url: string };

/** Elenco dei dati mancanti (400 all'emissione) con il collegamento alla scheda del cliente, se c'è. */
export function problemiEmissione(e: unknown): { messaggi: string[]; soggettoId: number | null } | null {
  if (!(e instanceof HttpErrorResponse) || e.status !== 400) return null;
  const errori = (e.error?.errors ?? {}) as Record<string, string[]>;
  const campi = ['azienda', 'cliente', 'fattura'].flatMap((c) => errori[c] ?? []);
  return campi.length ? { messaggi: campi, soggettoId: e.error?.soggettoId ?? null } : null;
}

/** Fatture dell'azienda corrente (area Gestione). */
@Injectable({ providedIn: 'root' })
export class FattureService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  private fatture(p = ''): string {
    return this.azienda.url(`gestione/fatture${p}`);
  }

  elenco(q: QueryElenco): Promise<PaginaFatture> {
    return firstValueFrom(this.http.get<PaginaFatture>(this.fatture(), { params: parametriElenco(q) }));
  }
  fattura(id: number): Promise<Fattura> {
    return firstValueFrom(this.http.get<Fattura>(this.fatture(`/${id}`)));
  }
  crea(x: DatiFattura): Promise<Fattura> {
    return firstValueFrom(this.http.post<Fattura>(this.fatture(), x));
  }
  salva(id: number, x: DatiFattura): Promise<Fattura> {
    return firstValueFrom(this.http.put<Fattura>(this.fatture(`/${id}`), x));
  }
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.fatture(`/${id}`)));
  }
  emetti(id: number, xmin: number, scadenze?: { data: string; importo: number }[]): Promise<Fattura> {
    return firstValueFrom(this.http.post<Fattura>(this.fatture(`/${id}/emetti`), { xmin, scadenze: scadenze ?? null }));
  }
  caricata(id: number, data: string | null): Promise<Fattura> {
    return firstValueFrom(this.http.post<Fattura>(this.fatture(`/${id}/caricata`), { data }));
  }
  scartata(id: number, motivo: string): Promise<Fattura> {
    return firstValueFrom(this.http.post<Fattura>(this.fatture(`/${id}/scartata`), { motivo }));
  }
  correggi(id: number): Promise<Fattura> {
    return firstValueFrom(this.http.post<Fattura>(this.fatture(`/${id}/correggi`), {}));
  }
  notaCredito(id: number, righe: RigaRichiesta[] | null, causale: string | null = null): Promise<Fattura> {
    return firstValueFrom(this.http.post<Fattura>(this.fatture(`/${id}/nota-credito`), { righe, causale }));
  }
  daCaricare(): Promise<DaCaricare[]> {
    return firstValueFrom(this.http.get<DaCaricare[]>(this.fatture('/da-caricare')));
  }

  xml(id: number): Promise<DocumentoFattura> {
    return this.scarica(this.fatture(`/${id}/xml`), 'Fattura.xml');
  }
  pdf(id: number): Promise<DocumentoFattura> {
    return this.scarica(this.fatture(`/${id}/pdf`), 'Fattura.pdf');
  }
  /** Zip del mese per il commercialista: XML, PDF e registro Excel. */
  async esporta(anno: number, mese: number): Promise<FileScaricato> {
    const r = await firstValueFrom(
      this.http.get(this.fatture('/esporta'), { params: { anno, mese }, observe: 'response', responseType: 'blob' }),
    );
    return {
      blob: r.body!,
      nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), `fatture-${anno}-${mese}.zip`),
    };
  }

  private async scarica(url: string, predefinito: string): Promise<DocumentoFattura> {
    const r = await firstValueFrom(this.http.get(url, { observe: 'response', responseType: 'blob' }));
    const blob = r.body!;
    if (r.headers.get('Content-Type')?.startsWith('application/json')) {
      return { url: (JSON.parse(await blob.text()) as { url: string }).url };
    }
    return { file: { blob, nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), predefinito) } };
  }

  // --- Dalla commessa ---

  fatturazione(commessaId: number): Promise<FatturazioneCommessa> {
    return firstValueFrom(
      this.http.get<FatturazioneCommessa>(this.azienda.url(`gestione/commesse/${commessaId}/fatturazione`)),
    );
  }
  acconto(commessaId: number, x: { rataId: number | null; importo: number | null }): Promise<Fattura> {
    return firstValueFrom(
      this.http.post<Fattura>(this.azienda.url(`gestione/commesse/${commessaId}/fatture/acconto`), x),
    );
  }
  aConsuntivo(commessaId: number, ricaricoEsterni: number): Promise<Fattura> {
    return firstValueFrom(
      this.http.post<Fattura>(this.azienda.url(`gestione/commesse/${commessaId}/fatture/consuntivo`), {
        ricaricoEsterni,
      }),
    );
  }
  saldo(commessaId: number): Promise<Fattura> {
    return firstValueFrom(
      this.http.post<Fattura>(this.azienda.url(`gestione/commesse/${commessaId}/fatture/saldo`), {}),
    );
  }

  // --- Numerazione (Amministratore) ---

  numerazione(anno: number): Promise<NumerazioneFatture> {
    return firstValueFrom(
      this.http.get<NumerazioneFatture>(this.azienda.url('admin/impostazioni/numerazione-fatture'), {
        params: { anno },
      }),
    );
  }
  impostaNumerazione(anno: number, ultimoNumero: number): Promise<NumerazioneFatture> {
    return firstValueFrom(
      this.http.put<NumerazioneFatture>(this.azienda.url('admin/impostazioni/numerazione-fatture'), {
        anno,
        ultimoNumero,
      }),
    );
  }
}
