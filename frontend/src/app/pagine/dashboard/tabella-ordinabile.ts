import { Component, computed, input, signal } from '@angular/core';
import { Direzione, ordina } from '../../core/dashboard.service';

/** Colonna di una tabella ordinabile: le numeriche sono allineate a destra e partono in ordine decrescente. */
export interface Colonna<T> {
  chiave: keyof T & string;
  etichetta: string;
  formato?: (v: T[keyof T], riga: T) => string;
  numerica?: boolean;
}

/**
 * Tabella con intestazioni cliccabili: il primo clic ordina la colonna (decrescente se numerica), il secondo inverte.
 * L'ordine iniziale è quello delle righe ricevute (già ordinate dal server).
 */
@Component({
  selector: 'app-tabella-ordinabile',
  styles: `
    :host { display: block; overflow-x: auto; }
    table { border-collapse: collapse; width: 100%; font-size: 0.85rem; }
    th, td { padding: 6px 8px; border-bottom: 1px solid var(--ion-color-step-100, #eee); white-space: nowrap; }
    th { text-align: left; font-weight: 600; }
    th button { all: unset; cursor: pointer; display: inline-flex; gap: 2px; align-items: center; }
    th button:focus-visible { outline: 2px solid var(--ion-color-primary); }
    .num { text-align: right; }
    th.num button { flex-direction: row-reverse; }
    .vuota { color: var(--ion-color-medium); padding: 8px; }
  `,
  template: `
    @if (righe().length) {
      <table [attr.data-testid]="testid()">
        <thead>
          <tr>
            @for (c of colonne(); track c.chiave) {
              <th [class.num]="c.numerica" [attr.aria-sort]="aria(c.chiave)">
                <button type="button" (click)="ordinaPer(c)" [attr.data-testid]="testid() + '-ordina-' + c.chiave">
                  {{ c.etichetta }}<span aria-hidden="true">{{ freccia(c.chiave) }}</span>
                </button>
              </th>
            }
          </tr>
        </thead>
        <tbody>
          @for (r of ordinate(); track $index) {
            <tr>
              @for (c of colonne(); track c.chiave) {
                <td [class.num]="c.numerica">{{ c.formato ? c.formato(r[c.chiave], r) : r[c.chiave] }}</td>
              }
            </tr>
          }
        </tbody>
      </table>
    } @else {
      <p class="vuota">Nessun dato nel periodo.</p>
    }
  `,
})
export class TabellaOrdinabileComponent<T> {
  readonly righe = input.required<T[]>();
  readonly colonne = input.required<Colonna<T>[]>();
  readonly testid = input('tabella');

  private readonly chiave = signal<keyof T | null>(null);
  private readonly direzione = signal<Direzione>('desc');

  readonly ordinate = computed(() => {
    const k = this.chiave();
    return k === null ? this.righe() : ordina(this.righe(), k, this.direzione());
  });

  ordinaPer(c: Colonna<T>) {
    if (this.chiave() === c.chiave) this.direzione.update((d) => (d === 'asc' ? 'desc' : 'asc'));
    else {
      this.chiave.set(c.chiave);
      this.direzione.set(c.numerica ? 'desc' : 'asc');
    }
  }

  freccia(k: string) { return this.chiave() !== k ? '' : this.direzione() === 'asc' ? ' ▲' : ' ▼'; }
  aria(k: string) { return this.chiave() !== k ? null : this.direzione() === 'asc' ? 'ascending' : 'descending'; }
}
