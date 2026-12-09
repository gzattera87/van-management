import { Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ClienteOperatore, IndirizzoInput, IndirizzoOperatore } from './modelli';
import { RisorsaConEtag } from './risorsa-con-etag';

/**
 * Clienti attivi per l'inserimento degli interventi (Operatori e Amministratori): nome, indirizzi, coordinate e note
 * di accesso, senza dati fiscali né distanze. Cache locale con ETag: serve anche al GPS e all'uso offline.
 */
@Injectable({ providedIn: 'root' })
export class ClientiService extends RisorsaConEtag<ClienteOperatore[]> {
  readonly clienti = this.dati.asReadonly();

  constructor() {
    super('clienti', 'clienti');
  }

  /** Cliente trovato sul posto: nasce "Da verificare" per l'amministratore e si può usare subito. */
  async suggerisci(nome: string, indirizzo: IndirizzoInput): Promise<ClienteOperatore> {
    const c = await firstValueFrom(this.http.post<ClienteOperatore>(this.azienda.url('clienti'), { nome, indirizzo }));
    this.aggiungiLocale(c);
    return c;
  }

  /** Indirizzo mancante di un cliente esistente: rimette il cliente "Da verificare". */
  async suggerisciIndirizzo(clienteId: number, indirizzo: IndirizzoInput): Promise<IndirizzoOperatore> {
    const i = await firstValueFrom(this.http.post<IndirizzoOperatore>(this.azienda.url(`clienti/${clienteId}/indirizzi`), indirizzo));
    const c = this.clienti()?.find((x) => x.id === clienteId);
    if (c) this.aggiungiLocale({ ...c, indirizzi: [...c.indirizzi, i] });
    return i;
  }

  /** Il nuovo dato è subito disponibile anche offline; l'ETag si azzera perché la copia locale è stata toccata. */
  private aggiungiLocale(c: ClienteOperatore) {
    const elenco = (this.clienti() ?? []).filter((x) => x.id !== c.id);
    this.aggiornaLocale([...elenco, c].sort((a, b) => a.nome.localeCompare(b.nome, 'it')));
  }
}
