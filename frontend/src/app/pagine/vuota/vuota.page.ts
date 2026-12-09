import { Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { IonContent } from '@ionic/angular';

/** Segnaposto delle schede che riempiono le change successive. */
@Component({
  selector: 'app-vuota',
  imports: [IonContent],
  template: `<ion-content class="ion-padding"><h2>{{ titolo }}</h2><p>In arrivo.</p></ion-content>`,
})
export class VuotaPage {
  titolo = inject(ActivatedRoute).snapshot.data['titolo'] as string;
}
