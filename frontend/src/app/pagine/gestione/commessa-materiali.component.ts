import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { MaterialiService, type Materiale } from '../../core/materiali.service';

const quantita = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 3 });

/** Materiali della commessa: previsto, prelevato e ciò che manca. */
@Component({
  selector: 'app-commessa-materiali',
  imports: [RouterLink, IonText],
  template: `
    <h2>Materiali</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    @if (materiali().length) {
      <table data-testid="materiali-commessa">
        <thead>
          <tr>
            <th scope="col">Articolo</th>
            <th scope="col" class="num">Previsto</th>
            <th scope="col" class="num">Prelevato</th>
            <th scope="col" class="num">Mancante</th>
            <th scope="col" class="num">A scaffale</th>
          </tr>
        </thead>
        <tbody>
          @for (m of materiali(); track m.articoloId) {
            <tr data-testid="materiale">
              <td>
                @if (m.gestito) {
                  <a [routerLink]="['/gestione/magazzino', m.articoloId]">{{ m.codice }}</a>
                } @else {
                  {{ m.codice }}
                }
                · {{ m.descrizione }}
                @if (m.extra) {
                  (extra)
                }
              </td>
              <td class="num">{{ q(m.previsto) }} {{ m.unita }}</td>
              <td class="num" data-testid="prelevato">{{ q(m.prelevato) }}</td>
              <td class="num">{{ m.gestito ? q(mancante(m)) : '—' }}</td>
              <td class="num">{{ m.giacenza === null ? 'non a magazzino' : q(m.giacenza) }}</td>
            </tr>
          }
        </tbody>
      </table>
    } @else {
      <p>Nessun materiale previsto né prelevato.</p>
    }
  `,
  styles: `
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      text-align: left;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .num {
      text-align: right;
    }
  `,
})
export class CommessaMaterialiComponent {
  private readonly api = inject(MaterialiService);

  readonly commessaId = input.required<number>();
  readonly materiali = signal<Materiale[]>([]);
  readonly errore = signal('');

  constructor() {
    effect(() => {
      const id = this.commessaId();
      untracked(() => void this.ricarica(id));
    });
  }

  async ricarica(id = this.commessaId()): Promise<void> {
    try {
      this.materiali.set(await this.api.materiali(id));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  q(v: number): string {
    return quantita.format(v);
  }

  mancante(m: Materiale): number {
    return Math.max(0, Math.round((m.previsto - m.prelevato) * 1000) / 1000);
  }
}
