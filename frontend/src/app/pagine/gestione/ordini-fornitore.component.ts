import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonText } from '@ionic/angular';

import { AcquistiService, type OrdineElenco } from '../../core/acquisti.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro } from '../../core/formati';

/** Ultimi ordini nella scheda del fornitore. */
@Component({
  selector: 'app-ordini-fornitore',
  imports: [RouterLink, IonText],
  template: `
    <h2>Ordini</h2>
    @if (errore()) {
      <ion-text color="medium"
        ><p>Ordini non disponibili: {{ errore() }}</p></ion-text
      >
    } @else if (ordini().length) {
      <ul data-testid="ordini-fornitore">
        @for (o of ordini(); track o.id) {
          <li>
            <a [routerLink]="['/gestione/acquisti', o.id]">{{ o.numero }}/{{ o.anno }}</a>
            · {{ giorno(o.data) }} · {{ euro(o.totale) }} · {{ o.stato }}
            @if (o.inRitardo) {
              · in ritardo
            }
          </li>
        }
      </ul>
      @if (totale() > ordini().length) {
        <p>
          <a routerLink="/gestione/acquisti">Tutti gli ordini ({{ totale() }})</a>
        </p>
      }
    } @else {
      <p>Nessun ordine.</p>
    }
  `,
})
export class OrdiniFornitoreComponent {
  private readonly api = inject(AcquistiService);

  readonly soggettoId = input.required<number>();
  readonly ordini = signal<OrdineElenco[]>([]);
  readonly totale = signal(0);
  readonly errore = signal('');
  readonly euro = euro;
  readonly giorno = dataIt;

  constructor() {
    effect(() => {
      const id = this.soggettoId();
      untracked(() => void this.carica(id));
    });
  }

  private async carica(id: number): Promise<void> {
    try {
      const p = await this.api.delFornitore(id);
      this.ordini.set(p.elementi);
      this.totale.set(p.totale);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}
