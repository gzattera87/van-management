import { Injectable } from '@angular/core';
import { Cataloghi } from './modelli';
import { RisorsaConEtag } from './risorsa-con-etag';

/**
 * Cataloghi per l'inserimento (attività, attrezzature, mezzi, passo delle durate), senza prezzi.
 * Cache in memoria e in localStorage per azienda, rivalidata con l'ETag; senza rete si usa l'ultima copia.
 */
@Injectable({ providedIn: 'root' })
export class CataloghiService extends RisorsaConEtag<Cataloghi> {
  readonly cataloghi = this.dati.asReadonly();

  constructor() {
    super('cataloghi', 'cataloghi');
  }
}
