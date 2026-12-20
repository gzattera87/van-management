import { Component } from '@angular/core';
import { IonIcon, IonLabel, IonTabBar, IonTabButton, IonTabs } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { hammerOutline } from 'ionicons/icons';

/** Area Officina: schede in basso. Le altre funzioni di lavoro arriveranno in seguito. */
@Component({
  selector: 'app-officina',
  imports: [IonTabs, IonTabBar, IonTabButton, IonIcon, IonLabel],
  template: `
    <ion-tabs>
      <ion-tab-bar slot="bottom">
        <ion-tab-button tab="lavori" data-testid="scheda-lavori">
          <ion-icon name="hammer-outline" /><ion-label>Lavori</ion-label>
        </ion-tab-button>
      </ion-tab-bar>
    </ion-tabs>
  `,
})
export class OfficinaPage {
  constructor() {
    addIcons({ hammerOutline });
  }
}
