import { Injectable } from '@angular/core';
import { Attrezzatura, Cataloghi, Mezzo, TipoAttivita } from './modelli';
import { RisorsaConEtag } from './risorsa-con-etag';

const accoda = <T extends { id: number }>(elenco: T[], voce: T): T[] => [...elenco.filter((x) => x.id !== voce.id), voce];

/**
 * Cataloghi per l'inserimento (attività, attrezzature, mezzi, passo delle durate), senza prezzi.
 * Cache in memoria e in IndexedDB per azienda, rivalidata con l'ETag; senza rete si usa l'ultima copia.
 */
@Injectable({ providedIn: 'root' })
export class CataloghiService extends RisorsaConEtag<Cataloghi> {
  readonly cataloghi = this.dati.asReadonly();

  constructor() {
    super('cataloghi', 'cataloghi');
  }

  // Voci create dall'Amministratore mentre compila un modulo: entrano subito nella copia locale, senza prezzi.

  aggiungiAttivita({ id, nome }: TipoAttivita): Promise<void> {
    return this.modificaLocale((c) => ({ ...c, attivita: accoda(c.attivita, { id, nome }) }));
  }

  aggiungiAttrezzatura({ id, nome, tipoCosto, unitaMisura }: Attrezzatura): Promise<void> {
    return this.modificaLocale((c) => ({ ...c, attrezzature: accoda(c.attrezzature, { id, nome, tipoCosto, unitaMisura }) }));
  }

  aggiungiMezzo({ id, nome, targa }: Mezzo): Promise<void> {
    return this.modificaLocale((c) => ({ ...c, mezzi: accoda(c.mezzi, { id, nome, targa }) }));
  }
}
