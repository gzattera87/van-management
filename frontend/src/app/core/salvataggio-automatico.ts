import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';

import { messaggioErroreApi } from './errori';

export type StatoSalvataggio = 'salvato' | 'modificato' | 'salvataggio' | 'errore' | 'conflitto';

/** Attesa dopo l'ultima modifica (design D4). */
export const ATTESA_SALVATAGGIO = 2000;
/** Dopo un errore di rete o del server (per esempio il database che si risveglia) si riprova da soli. */
export const ATTESA_RIPROVA = 5000;

/**
 * Salva da solo dopo l'ultima modifica, una richiesta alla volta. Le modifiche fatte mentre si salva si salvano dopo;
 * un errore non le perde; un conflitto (409) ferma tutto finché non si ricarica.
 */
export class SalvataggioAutomatico {
  readonly stato = signal<StatoSalvataggio>('salvato');
  readonly errore = signal('');

  private versione = 0;
  private salvata = 0;
  private timer?: ReturnType<typeof setTimeout>;
  private inCorso?: Promise<void>;

  constructor(private readonly salva: () => Promise<void>) {}

  get daSalvare(): boolean {
    return this.versione !== this.salvata;
  }

  modificato(): void {
    this.versione++;
    if (this.stato() === 'conflitto') return;
    this.stato.set('modificato');
    this.programma(ATTESA_SALVATAGGIO);
  }

  /** Salva subito ciò che manca; false se non ci è riuscito. */
  async subito(): Promise<boolean> {
    clearTimeout(this.timer);
    while (this.daSalvare || this.inCorso) {
      await this.esegui();
      if (this.stato() === 'errore' || this.stato() === 'conflitto') return false;
    }
    return this.stato() !== 'conflitto';
  }

  /** Il documento è stato ricaricato: le modifiche locali non ci sono più. */
  azzera(): void {
    clearTimeout(this.timer);
    this.salvata = this.versione;
    this.stato.set('salvato');
    this.errore.set('');
  }

  ferma(): void {
    clearTimeout(this.timer);
  }

  private programma(attesa: number): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => void this.esegui(), attesa);
  }

  private esegui(): Promise<void> {
    if (this.inCorso) return this.inCorso;
    if (!this.daSalvare || this.stato() === 'conflitto') return Promise.resolve();
    clearTimeout(this.timer);
    const versione = this.versione;
    this.stato.set('salvataggio');
    this.errore.set('');
    this.inCorso = this.salva()
      .then(() => {
        this.salvata = versione;
        if (this.daSalvare) {
          this.stato.set('modificato');
          this.programma(ATTESA_SALVATAGGIO);
        } else this.stato.set('salvato');
      })
      .catch((e: unknown) => {
        const codice = e instanceof HttpErrorResponse ? e.status : -1;
        this.errore.set(messaggioErroreApi(e));
        if (codice === 409) {
          this.stato.set('conflitto');
          return;
        }
        this.stato.set('errore');
        if (codice === 0 || codice >= 500) this.programma(ATTESA_RIPROVA);
      })
      .finally(() => (this.inCorso = undefined));
    return this.inCorso;
  }
}
