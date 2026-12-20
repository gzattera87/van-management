import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonItem, IonLabel, IonList, IonText } from '@ionic/angular';

import { CommesseService, ETICHETTA_STATO, etichettaCommessa, type CommessaElenco } from '../../core/commesse.service';
import { Scheda } from '../../shared/scheda';

/** Commesse di un cliente o di un veicolo, nelle loro schede. */
@Component({
  selector: 'app-commesse-collegate',
  imports: [RouterLink, IonList, IonItem, IonLabel, IonBadge, IonButton, IonText],
  template: `
    <h2>Commesse</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    <ion-list>
      @for (c of commesse(); track c.id) {
        <ion-item [routerLink]="['/gestione/commesse', c.id]" data-testid="commessa-collegata">
          <ion-label class="ion-text-wrap">
            <h3>{{ numero(c) }} · {{ c.titolo }}</h3>
            <p>{{ c.veicolo ?? 'Veicolo da indicare' }}</p>
          </ion-label>
          <ion-badge [color]="c.stato === 'Annullata' ? 'medium' : 'primary'">{{ stati[c.stato] }}</ion-badge>
        </ion-item>
      }
    </ion-list>
    <ion-button
      fill="outline"
      routerLink="/gestione/commesse/nuova"
      [queryParams]="filtro()"
      data-testid="commessa-nuova-collegata"
    >
      Nuovo intervento
    </ion-button>
  `,
})
export class CommesseCollegateComponent extends Scheda implements OnInit {
  private readonly api = inject(CommesseService);

  readonly soggettoId = input<number>();
  /** Con il veicolo, `soggettoId` è il proprietario da proporre nel nuovo intervento. */
  readonly veicoloId = input<number>();

  readonly commesse = signal<CommessaElenco[]>([]);
  readonly stati = ETICHETTA_STATO;
  readonly numero = etichettaCommessa;

  filtro(): { soggettoId?: number; veicoloId?: number } {
    return { soggettoId: this.soggettoId(), veicoloId: this.veicoloId() };
  }

  async ngOnInit(): Promise<void> {
    const veicoloId = this.veicoloId();
    await this.esegui(async () =>
      this.commesse.set(
        veicoloId ? await this.api.delVeicolo(veicoloId) : await this.api.delSoggetto(this.soggettoId()!),
      ),
    );
  }
}
