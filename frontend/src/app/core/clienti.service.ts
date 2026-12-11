import { Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Cliente, ClienteOperatore, IndirizzoCliente, IndirizzoInput, IndirizzoOperatore } from './modelli';
import { RisorsaConEtag } from './risorsa-con-etag';

/** Solo i campi visibili anche all'Operatore: niente distanze. */
const indirizzoOperatore = (
  { id, etichetta, indirizzoCompleto, latitudine, longitudine, noteAccesso, predefinito }: IndirizzoCliente,
): IndirizzoOperatore => ({ id, etichetta, indirizzoCompleto, latitudine, longitudine, noteAccesso, predefinito });

const conCliente = (elenco: ClienteOperatore[], c: ClienteOperatore) =>
  [...elenco.filter((x) => x.id !== c.id), c].sort((a, b) => a.nome.localeCompare(b.nome, 'it'));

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

  /** Cliente creato dall'Amministratore mentre compila un modulo: nella copia locale senza dati fiscali. */
  aggiungiCliente({ id, nome, indirizzi }: Cliente): Promise<void> {
    const c: ClienteOperatore = { id, nome, indirizzi: indirizzi.filter((i) => i.attivo).map(indirizzoOperatore) };
    return this.modificaLocale((elenco) => conCliente(elenco, c));
  }

  /** Indirizzo creato dall'Amministratore per un cliente esistente; se predefinito prende il posto del precedente. */
  aggiungiIndirizzo(clienteId: number, indirizzo: IndirizzoCliente): Promise<void> {
    const nuovo = indirizzoOperatore(indirizzo);
    return this.modificaLocale((elenco) => elenco.map((c) => (c.id !== clienteId ? c : {
      ...c,
      indirizzi: [...c.indirizzi.map((i) => (nuovo.predefinito ? { ...i, predefinito: false } : i)), nuovo],
    })));
  }

  /** Il nuovo dato è subito disponibile anche offline; l'ETag si azzera perché la copia locale è stata toccata. */
  private aggiungiLocale(c: ClienteOperatore) {
    this.aggiornaLocale(conCliente(this.clienti() ?? [], c));
  }
}
