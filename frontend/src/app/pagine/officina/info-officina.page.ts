import { Component } from '@angular/core';
import { IonContent } from '@ionic/angular';

@Component({
  selector: 'app-info-officina',
  imports: [IonContent],
  template: `
    <ion-content class="ion-padding">
      <h1>Officina</h1>
      <p data-testid="officina-vuota">
        Qui arriveranno le funzioni di lavoro dell'officina. Per ora non c'è nulla da fare.
      </p>
    </ion-content>
  `,
})
export class InfoOfficinaPage {}
