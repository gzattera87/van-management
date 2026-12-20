import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import type { QueryElenco } from '../../core/modelli';
import { VeicoliService, type Veicolo } from '../../core/veicoli.service';
import type { Colonna } from '../../shared/elenco/elenco.component';
import { ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-veicoli',
  imports: [IonContent, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Veicoli</h1>
      <ion-button routerLink="/gestione/veicoli/nuovo" data-testid="nuovo">Nuovo veicolo</ion-button>
      <app-elenco [colonne]="colonne" [carica]="carica" [collegamento]="collegamento" (riattiva)="riattiva($event)" />
    </ion-content>
  `,
})
export class VeicoliPage implements ViewWillEnter {
  private readonly api = inject(VeicoliService);
  private readonly elenco = viewChild.required<ElencoComponent<Veicolo>>(ElencoComponent);

  readonly colonne: Colonna<Veicolo>[] = [
    { chiave: 'targa', titolo: 'Targa', valore: (v) => v.targa ?? v.telaio ?? '', ordinabile: true },
    {
      chiave: 'marca',
      titolo: 'Veicolo',
      valore: (v) => [v.marca, v.modello, v.versione].filter(Boolean).join(' '),
      ordinabile: true,
    },
    { chiave: 'proprietario', titolo: 'Proprietario', valore: (v) => v.proprietario ?? '' },
    { chiave: 'telaio', titolo: 'Telaio', valore: (v) => v.telaio ?? '' },
  ];
  readonly carica = (q: QueryElenco) => this.api.veicoli(q);
  readonly collegamento = (v: Veicolo) => ['/gestione/veicoli', v.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(v: Veicolo): Promise<void> {
    try {
      await this.api.salva({ ...v, attivo: true }, v.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
