import { Component, computed, inject, input, signal, type OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonItem, IonLabel, IonList, IonText } from '@ionic/angular';

import { dataIt, euro } from '../../core/formati';
import { etichettaNumero, PreventiviService, type PreventivoElenco } from '../../core/preventivi.service';
import { Scheda } from '../../shared/scheda';

/** Preventivi di un cliente o di un veicolo, nelle loro schede. */
@Component({
  selector: 'app-preventivi-collegati',
  imports: [RouterLink, IonList, IonItem, IonLabel, IonBadge, IonButton, IonText],
  template: `
    <h2>Preventivi</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    <ion-list>
      @for (p of preventivi(); track p.id) {
        <ion-item [routerLink]="['/gestione/preventivi', p.id]" data-testid="preventivo-collegato">
          <ion-label class="ion-text-wrap">
            <h3>{{ numero(p) }} · {{ p.oggetto }}</h3>
            <p>{{ data(p.data) }} · {{ euro(p.totale) }}</p>
          </ion-label>
          <ion-badge [color]="p.scaduto ? 'warning' : 'medium'">{{ p.scaduto ? 'Scaduto' : p.stato }}</ion-badge>
        </ion-item>
      }
    </ion-list>
    <ion-button
      fill="outline"
      routerLink="/gestione/preventivi/nuovo"
      [queryParams]="filtro()"
      data-testid="preventivo-nuovo-collegato"
    >
      Nuovo preventivo
    </ion-button>
  `,
})
export class PreventiviCollegatiComponent extends Scheda implements OnInit {
  private readonly api = inject(PreventiviService);

  readonly soggettoId = input<number>();
  /** Con il veicolo, `soggettoId` è il proprietario da proporre nel nuovo preventivo. */
  readonly veicoloId = input<number>();

  readonly preventivi = signal<PreventivoElenco[]>([]);
  readonly filtro = computed(() => ({ soggettoId: this.soggettoId(), veicoloId: this.veicoloId() }));
  readonly numero = etichettaNumero;
  readonly data = dataIt;
  readonly euro = euro;

  async ngOnInit(): Promise<void> {
    const veicoloId = this.veicoloId();
    const filtro = veicoloId ? { veicoloId } : { soggettoId: this.soggettoId()! };
    await this.esegui(async () => this.preventivi.set(await this.api.collegati(filtro)));
  }
}
