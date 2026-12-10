import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import {
  FatturazioneInput, FormatoPdf, MeseAnno, Periodo, ReportCliente, Ricalcolo, RiepilogoCliente, RiepilogoClienti, StatoMese,
} from './modelli';

/** File scaricato dall'API, con il nome indicato dal server (Content-Disposition). */
export interface FileScaricato { blob: Blob; nome: string }

/** Nome del file da `Content-Disposition` (preferisce `filename*`, in UTF-8). */
export function nomeDaContentDisposition(header: string | null, predefinito: string): string {
  if (!header) return predefinito;
  const esteso = /filename\*=UTF-8''([^;]+)/i.exec(header);
  if (esteso) return decodeURIComponent(esteso[1]);
  const semplice = /filename="?([^";]+)"?/i.exec(header);
  return semplice ? semplice[1] : predefinito;
}

/** Stato del mese per tutti (schede Oggi e Storico). */
@Injectable({ providedIn: 'root' })
export class StatoMeseService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  leggi(anno: number, mese: number) {
    return firstValueFrom(this.http.get<StatoMese>(this.azienda.url(`periodi/${anno}/${mese}`)));
  }
}

/** Chiusura mensile dell'Amministratore: stati, anomalie, ricalcolo, report e fatturazione. */
@Injectable({ providedIn: 'root' })
export class PeriodiService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private url(anno: number, mese: number, p = '') { return this.azienda.url(`admin/periodi/${anno}/${mese}${p}`); }

  anno(anno: number) { return firstValueFrom(this.http.get<MeseAnno[]>(this.azienda.url('admin/periodi'), { params: { anno } })); }
  leggi(anno: number, mese: number) { return firstValueFrom(this.http.get<Periodo>(this.url(anno, mese))); }

  avviaVerifica(anno: number, mese: number) { return this.azione(anno, mese, '/avvia-verifica'); }
  riapriModifiche(anno: number, mese: number) { return this.azione(anno, mese, '/riapri-modifiche'); }
  chiudi(anno: number, mese: number, confermaAnomalie: boolean) { return this.azione(anno, mese, '/chiudi', { confermaAnomalie }); }
  riapri(anno: number, mese: number, motivo: string) { return this.azione(anno, mese, '/riapri', { motivo }); }

  ignora(anno: number, mese: number, chiave: string) {
    return firstValueFrom(this.http.post<void>(this.url(anno, mese, `/anomalie/${encodeURIComponent(chiave)}/ignora`), {}));
  }

  ricalcola(anno: number, mese: number, simula: boolean) {
    return firstValueFrom(this.http.post<Ricalcolo>(this.url(anno, mese, '/ricalcola'), {}, simula ? { params: { simula: true } } : {}));
  }

  clienti(anno: number, mese: number) { return firstValueFrom(this.http.get<RiepilogoClienti>(this.url(anno, mese, '/clienti'))); }
  report(anno: number, mese: number, clienteId: number) {
    return firstValueFrom(this.http.get<ReportCliente>(this.url(anno, mese, `/clienti/${clienteId}`)));
  }

  fatturazione(anno: number, mese: number, clienteId: number, x: FatturazioneInput) {
    return firstValueFrom(this.http.put<RiepilogoCliente>(this.url(anno, mese, `/clienti/${clienteId}/fatturazione`), x));
  }

  /** Importo del canone del mese (rateo, sconto) finché il mese non è chiuso; `null` torna all'importo del contratto. */
  canone(anno: number, mese: number, clienteId: number, importo: number | null) {
    return firstValueFrom(this.http.put<ReportCliente>(this.url(anno, mese, `/clienti/${clienteId}/canone`), { importo }));
  }

  pdf(anno: number, mese: number, clienteId: number, formato: FormatoPdf, nascondiTariffe: boolean) {
    return this.scarica(this.url(anno, mese, `/clienti/${clienteId}/pdf`), { formato, nascondiTariffe },
      `green-sheets_${anno}-${String(mese).padStart(2, '0')}.pdf`);
  }

  excel(anno: number, mese: number) {
    return this.scarica(this.url(anno, mese, '/excel'), {}, `green-sheets_${anno}-${String(mese).padStart(2, '0')}.xlsx`);
  }

  private azione(anno: number, mese: number, p: string, corpo: object = {}) {
    return firstValueFrom(this.http.post<StatoMese>(this.url(anno, mese, p), corpo));
  }

  private async scarica(url: string, params: Record<string, string | boolean>, predefinito: string): Promise<FileScaricato> {
    const r: HttpResponse<Blob> = await firstValueFrom(this.http.get(url, { params, observe: 'response', responseType: 'blob' }));
    return { blob: r.body!, nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), predefinito) };
  }
}
