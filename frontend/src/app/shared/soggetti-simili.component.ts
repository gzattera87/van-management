import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton } from '@ionic/angular';

import type { SoggettoSimile } from '../core/soggetti.service';

/** Avviso di possibile doppione: si apre (o si usa) l'esistente, oppure si prosegue. */
@Component({
  selector: 'app-soggetti-simili',
  imports: [RouterLink, IonButton],
  template: `
    <div class="simili" role="alert" data-testid="simili">
      <p><strong>Esiste già un soggetto simile.</strong> Controlla che non sia lo stesso:</p>
      <ul>
        @for (s of simili(); track s.id) {
          <li>
            <span>{{ s.nomeCompleto }} (stesso {{ s.motivi.join(', ') }}){{ s.attivo ? '' : ' · disattivato' }}</span>
            @if (usabile()) {
              <ion-button size="small" fill="outline" (click)="usa.emit(s)" data-testid="usa-simile">Usa</ion-button>
            } @else {
              <ion-button
                size="small"
                fill="outline"
                [routerLink]="['/gestione/soggetti', s.id]"
                data-testid="apri-simile"
              >
                Apri
              </ion-button>
            }
          </li>
        }
      </ul>
      <ion-button size="small" (click)="prosegui.emit()" data-testid="salva-comunque">Salva comunque</ion-button>
    </div>
  `,
  styles: `
    .simili {
      padding: 12px;
      margin: 12px 0;
      border-radius: 8px;
      border: 1px solid var(--ion-color-warning);
    }
    ul {
      list-style: none;
      padding: 0;
    }
    li {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
    }
  `,
})
export class SoggettiSimiliComponent {
  readonly simili = input.required<SoggettoSimile[]>();
  /** True: l'esistente si sceglie (creazione rapida) invece di aprirne la scheda. */
  readonly usabile = input(false);
  readonly usa = output<SoggettoSimile>();
  readonly prosegui = output<void>();
}
