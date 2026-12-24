import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro } from '../../core/formati';
import { ScadenzarioService, type ElencoScadenze } from '../../core/scadenzario.service';

/** Quanto resta aperto di un soggetto o di una commessa, con le scadenze non saldate. */
@Component({
  selector: 'app-stato-pagamenti',
  imports: [RouterLink, IonText],
  template: `
    <h2>Pagamenti</h2>
    @if (errore()) {
      <ion-text color="medium"
        ><p>Pagamenti non disponibili: {{ errore() }}</p></ion-text
      >
    } @else if (dati(); as d) {
      @if (d.elementi.length) {
        <ul data-testid="stato-pagamenti">
          @for (s of d.elementi; track s.id) {
            <li>
              {{ giorno(s.data) }} · {{ s.descrizione }} · {{ s.verso === 'Incasso' ? 'da incassare' : 'da pagare' }}
              <strong>{{ euro(s.residuo) }}</strong>
              @if (s.pagato) {
                di {{ euro(s.importo) }}
              }
              @if (s.scaduta) {
                <ion-text color="danger">· scaduta</ion-text>
              }
            </li>
          }
        </ul>
        <p><a routerLink="/gestione/scadenzario">Vai allo scadenzario</a></p>
      } @else {
        <p data-testid="stato-pagamenti-vuoto">Nessuna scadenza aperta.</p>
      }
    }
  `,
})
export class StatoPagamentiComponent {
  private readonly api = inject(ScadenzarioService);

  readonly soggettoId = input<number>();
  readonly commessaId = input<number>();
  readonly dati = signal<ElencoScadenze | null>(null);
  readonly errore = signal('');
  readonly euro = euro;
  readonly giorno = dataIt;

  constructor() {
    effect(() => {
      const filtro = { soggettoId: this.soggettoId(), commessaId: this.commessaId() };
      untracked(() => void this.carica(filtro));
    });
  }

  private async carica(filtro: { soggettoId?: number; commessaId?: number }): Promise<void> {
    try {
      this.dati.set(await this.api.elenco({ ...filtro, stato: 'Aperte', dimensione: 200 }));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}
