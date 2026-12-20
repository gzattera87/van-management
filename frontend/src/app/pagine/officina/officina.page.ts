import { Component } from '@angular/core';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { informationCircleOutline } from 'ionicons/icons';

/** Area Officina: schede in basso. Le funzioni di lavoro arriveranno in seguito. */
@Component({
  selector: 'app-officina',
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel],
  template: `
    <ion-tabs>
      <ion-tab-bar slot="bottom">
        <ion-tab-button tab="info" data-testid="scheda-info">
          <ion-icon name="information-circle-outline" /><ion-label>Informazioni</ion-label>
        </ion-tab-button>
      </ion-tab-bar>
    </ion-tabs>
  `,
})
export class OfficinaPage {
  constructor() {
    addIcons({ informationCircleOutline });
  }
}
