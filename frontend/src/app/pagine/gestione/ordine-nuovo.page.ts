import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { IonContent, IonText } from '@ionic/angular';

import { AcquistiService } from '../../core/acquisti.service';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { Scheda } from '../../shared/scheda';

/** Scelto il fornitore nasce la bozza, che si compila nell'editor. */
@Component({
  selector: 'app-ordine-nuovo',
  imports: [RouterLink, IonContent, IonText, CampoRicercaComponent],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/acquisti">← Acquisti</a>
      <h1>Nuovo ordine</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      <app-campo-ricerca
        etichetta="Fornitore"
        [primaAttiva]="true"
        [cerca]="cerca"
        (scelta)="crea($event)"
        data-testid="campo-fornitore"
      />
    </ion-content>
  `,
  styles: `
    app-campo-ricerca {
      max-width: 480px;
    }
  `,
})
export class OrdineNuovoPage extends Scheda {
  private readonly api = inject(AcquistiService);
  private readonly soggetti = inject(SoggettiService);
  private readonly router = inject(Router);

  readonly cerca = async (q: string): Promise<Voce[]> =>
    (await this.soggetti.cercaFornitori(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  async crea(v: Voce | null): Promise<void> {
    if (!v || this.inCorso()) return;
    await this.esegui(async () => {
      const o = await this.api.crea({ fornitoreId: v.id, data: null, consegnaPrevista: null, note: null, righe: [] });
      await this.router.navigate(['/gestione/acquisti', o.id], { replaceUrl: true });
    });
  }
}
