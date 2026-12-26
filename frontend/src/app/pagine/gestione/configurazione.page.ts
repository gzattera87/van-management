import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonContent, IonItem, IonLabel, IonList } from '@ionic/angular';

/** Elenchi di base usati da articoli, distinte e preventivi. */
@Component({
  selector: 'app-configurazione',
  imports: [IonContent, IonList, IonItem, IonLabel, RouterLink],
  template: `
    <ion-content class="ion-padding">
      <h1>Configurazione</h1>
      <ion-list>
        @for (v of voci; track v.percorso) {
          <ion-item button [routerLink]="v.percorso" [attr.data-testid]="'config-' + v.testid">
            <ion-label>
              <h2>{{ v.titolo }}</h2>
              <p>{{ v.descrizione }}</p>
            </ion-label>
          </ion-item>
        }
      </ion-list>
    </ion-content>
  `,
})
export class ConfigurazionePage {
  readonly voci = [
    {
      percorso: '/gestione/categorie-articolo',
      testid: 'categorie',
      titolo: 'Categorie di articolo',
      descrizione: 'Categorie e sottocategorie',
    },
    {
      percorso: '/gestione/unita-misura',
      testid: 'unita',
      titolo: 'Unità di misura',
      descrizione: 'Sigle e decimali delle quantità',
    },
    {
      percorso: '/gestione/tipi-lavorazione',
      testid: 'lavorazioni',
      titolo: 'Tipi di lavorazione',
      descrizione: 'Tariffe di vendita e costi standard della manodopera',
    },
    {
      percorso: '/gestione/aliquote-iva',
      testid: 'aliquote',
      titolo: 'Aliquote IVA',
      descrizione: 'Percentuali, nature e aliquota predefinita',
    },
    {
      percorso: '/gestione/condizioni-pagamento',
      testid: 'condizioni-pagamento',
      titolo: 'Condizioni di pagamento',
      descrizione: 'Rate e scadenze di fatture emesse e ricevute',
    },
    {
      percorso: '/gestione/modalita-pagamento',
      testid: 'modalita-pagamento',
      titolo: 'Modalità di pagamento',
      descrizione: 'Bonifico, contanti, Ri.Ba. e il loro codice nella fattura elettronica',
    },
    {
      percorso: '/gestione/modelli-fascicolo',
      testid: 'modelli-fascicolo',
      titolo: 'Modelli di fascicolo',
      descrizione: 'Documenti da raccogliere per il collaudo',
    },
  ];
}
