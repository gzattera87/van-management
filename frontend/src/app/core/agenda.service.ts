import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { DbLocaleService, GiornoAgenda } from './db-locale.service';
import { erroreDiRete } from './errori';
import { oggiIso, spostaGiorni } from './formati';
import { AgendaVoce, LinkCalendario } from './modelli';
import { FileScaricato, nomeDaContentDisposition } from './periodi.service';

/** Giorni dopo oggi coperti da "Prossimi lavori". */
export const GIORNI_AGENDA = 14;
/** Giorni passati i cui lavori restano sul dispositivo. */
const GIORNI_PASSATI_IN_CACHE = 28;

export interface Agenda {
  voci: AgendaVoce[];
  /** null = appena letta dal server; altrimenti l'ora della copia locale usata perché manca la rete. */
  datiDel: Date | null;
}

function giorni(dal: string, al: string): string[] {
  const elenco: string[] = [];
  for (let d = dal; d <= al; d = spostaGiorni(d, 1)) elenco.push(d);
  return elenco;
}

/**
 * I propri lavori pianificati e il collegamento al calendario del telefono. Le giornate lette dal server restano nel
 * database locale dell'azienda e si usano quando manca la rete.
 */
@Injectable({ providedIn: 'root' })
export class AgendaService {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly dbLocale = inject(DbLocaleService);

  /** Lavori dal giorno `dal` al giorno `al` compresi. */
  async elenco(dal: string, al = dal): Promise<Agenda> {
    const id = this.azienda.aziendaId()!;
    try {
      const voci = await firstValueFrom(this.http.get<AgendaVoce[]>(this.azienda.url('agenda'), { params: { dal, al } }));
      await this.memorizza(id, dal, al, voci);
      return { voci, datiDel: null };
    } catch (e) {
      const locale = erroreDiRete(e) ? await this.leggiLocale(id, dal, al) : null;
      if (!locale) throw e;
      return locale;
    }
  }

  /** Lavori di un altro dipendente (area amministrativa): solo online, senza copia locale. */
  elencoDi(dipendenteId: number, dal: string, al = dal): Promise<AgendaVoce[]> {
    return firstValueFrom(this.http.get<AgendaVoce[]>(this.azienda.url('admin/agenda'), { params: { dipendenteId, dal, al } }));
  }

  /** Oggi e i prossimi giorni, per consultarli senza rete; toglie dalla copia locale le giornate più vecchie. */
  async aggiornaCache(): Promise<void> {
    const id = this.azienda.aziendaId()!;
    const oggi = oggiIso();
    await this.elenco(oggi, spostaGiorni(oggi, GIORNI_AGENDA));
    try {
      await (await this.dbLocale.db(id)).delete('agenda', IDBKeyRange.upperBound(spostaGiorni(oggi, -GIORNI_PASSATI_IN_CACHE), true));
    } catch {
      /* storage non disponibile */
    }
  }

  /** File .ics di un singolo lavoro ("Aggiungi al calendario"). */
  async ics(lavoroId: number): Promise<FileScaricato> {
    const r: HttpResponse<Blob> = await firstValueFrom(
      this.http.get(this.azienda.url(`agenda/${lavoroId}/ics`), { observe: 'response', responseType: 'blob' }));
    return { blob: r.body!, nome: nomeDaContentDisposition(r.headers.get('Content-Disposition'), `lavoro-${lavoroId}.ics`) };
  }

  linkCalendario() {
    return firstValueFrom(this.http.get<LinkCalendario>(this.azienda.url('calendario')));
  }

  rigeneraCalendario() {
    return firstValueFrom(this.http.post<LinkCalendario>(this.azienda.url('calendario/rigenera'), {}));
  }

  private async memorizza(aziendaId: number, dal: string, al: string, voci: AgendaVoce[]) {
    const aggiornatoIl = new Date().toISOString();
    try {
      const tx = (await this.dbLocale.db(aziendaId)).transaction('agenda', 'readwrite');
      await Promise.all([
        ...giorni(dal, al).map((data) => tx.store.put({ data, voci: voci.filter((v) => v.data === data), aggiornatoIl })),
        tx.done,
      ]);
    } catch {
      /* storage non disponibile o pieno: si lavora senza copia locale */
    }
  }

  /** Le giornate presenti nella copia locale (anche non tutte), con l'ora della meno recente; null se non ce n'è nessuna. */
  private async leggiLocale(aziendaId: number, dal: string, al: string): Promise<Agenda | null> {
    try {
      const db = await this.dbLocale.db(aziendaId);
      const trovate = (await Promise.all(giorni(dal, al).map((d) => db.get('agenda', d)))).filter((g): g is GiornoAgenda => !!g);
      if (!trovate.length) return null;
      const meno = trovate.map((g) => g.aggiornatoIl).sort()[0];
      return { voci: trovate.flatMap((g) => g.voci), datiDel: new Date(meno) };
    } catch {
      return null;
    }
  }
}
