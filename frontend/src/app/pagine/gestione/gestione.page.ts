import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { addIcons } from 'ionicons';
import { calendarOutline, constructOutline, statsChartOutline, timeOutline } from 'ionicons/icons';
import {
  IonContent, IonHeader, IonIcon, IonItem, IonLabel, IonList, IonRouterLink, IonTitle, IonToolbar,
} from '@ionic/angular';
import { AREE_GESTIONE } from './aree';

/** Scheda "Gestione": l'elenco delle funzioni dell'Amministratore che non hanno una scheda propria. */
@Component({
  selector: 'app-gestione',
  imports: [RouterLink, IonRouterLink,IonHeader, IonToolbar, IonTitle, IonContent, IonList, IonItem, IonIcon, IonLabel],
  template: `
    <ion-header><ion-toolbar><ion-title>Gestione</ion-title></ion-toolbar></ion-header>
    <ion-content>
      <ion-list>
        @for (a of aree; track a.tab) {
          <ion-item button [routerLink]="'/' + a.tab" routerDirection="root" [attr.data-testid]="'gestione-' + a.tab">
            <ion-icon slot="start" [name]="a.icona" aria-hidden="true" /><ion-label>{{ a.etichetta }}</ion-label>
          </ion-item>
        }
      </ion-list>
    </ion-content>`,
})
export class GestionePage {
  readonly aree = AREE_GESTIONE;

  constructor() {
    addIcons({ timeOutline, calendarOutline, statsChartOutline, constructOutline });
  }
}
