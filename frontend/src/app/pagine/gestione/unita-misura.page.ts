import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBackButton, IonButton, IonButtons, IonContent, type ViewWillEnter } from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import type { QueryElenco, UnitaMisura } from '../../core/modelli';
import { Colonna, ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-unita-misura',
  imports: [IonContent, IonButtons, IonBackButton, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <ion-buttons>
        <ion-back-button defaultHref="/gestione/configurazione" text="Configurazione" />
      </ion-buttons>
      <h1>Unità di misura</h1>
      <ion-button routerLink="/gestione/unita-misura/nuova" data-testid="nuovo">Nuova unità</ion-button>
      <ion-button fill="outline" routerLink="/gestione/importa/unita-misura" data-testid="importa-excel">
        Importa da Excel
      </ion-button>
      <app-elenco [colonne]="colonne" [carica]="carica" [collegamento]="collegamento" (riattiva)="riattiva($event)" />
    </ion-content>
  `,
})
export class UnitaMisuraPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly elenco = viewChild.required<ElencoComponent<UnitaMisura>>(ElencoComponent);

  readonly colonne: Colonna<UnitaMisura>[] = [
    { chiave: 'sigla', titolo: 'Sigla', valore: (u) => u.sigla, ordinabile: true },
    { chiave: 'descrizione', titolo: 'Descrizione', valore: (u) => u.descrizione ?? '', ordinabile: true },
    { chiave: 'decimali', titolo: 'Decimali', valore: (u) => String(u.decimali), ordinabile: true },
    { chiave: 'ordine', titolo: 'Ordine', valore: (u) => String(u.ordine), ordinabile: true },
  ];
  readonly carica = (q: QueryElenco) => this.api.unitaMisura(q);
  readonly collegamento = (u: UnitaMisura) => ['/gestione/unita-misura', u.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(u: UnitaMisura): Promise<void> {
    try {
      const { sigla, descrizione, decimali, ordine } = u;
      await this.api.salvaUnita({ sigla, descrizione, decimali, ordine, attivo: true }, u.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
