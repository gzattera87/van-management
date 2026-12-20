import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonItem, IonLabel, IonList, IonText } from '@ionic/angular';

import { DistinteService, type UtilizzoArticolo } from '../../core/distinte.service';
import { Scheda } from '../../shared/scheda';

/** Le distinte attive o in bozza che contengono l'articolo. */
@Component({
  selector: 'app-usato-in',
  imports: [RouterLink, IonList, IonItem, IonLabel, IonText],
  template: `
    <h2>Dove è usato</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    @if (usi(); as elenco) {
      @if (elenco.length) {
        <ion-list>
          @for (u of elenco; track u.distintaId) {
            <ion-item [routerLink]="['/gestione/articoli', u.articoloId]" data-testid="utilizzo">
              <ion-label class="ion-text-wrap">
                <h3>{{ u.codice }} · {{ u.descrizione }}</h3>
                <p>
                  versione {{ u.versione }} ({{ u.stato }}) · {{ u.quantita.toLocaleString('it-IT') }} {{ u.unita }}
                </p>
              </ion-label>
            </ion-item>
          }
        </ion-list>
      } @else {
        <p>In nessuna distinta.</p>
      }
    }
  `,
})
export class UsatoInComponent extends Scheda implements OnInit {
  private readonly api = inject(DistinteService);

  readonly articoloId = input.required<number>();
  readonly usi = signal<UtilizzoArticolo[] | null>(null);

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => this.usi.set(await this.api.usatoIn(this.articoloId())));
  }
}
