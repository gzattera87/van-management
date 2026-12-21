import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBackButton, IonButton, IonButtons, IonContent, type ViewWillEnter } from '@ionic/angular';

import { ArticoliService } from '../../core/articoli.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import type { AliquotaIva, QueryElenco } from '../../core/modelli';
import type { Colonna } from '../../shared/elenco/elenco.component';
import { ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-aliquote-iva',
  imports: [IonContent, IonButtons, IonBackButton, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <ion-buttons>
        <ion-back-button defaultHref="/gestione/configurazione" text="Configurazione" />
      </ion-buttons>
      <h1>Aliquote IVA</h1>
      @if (azienda.amministratore()) {
        <ion-button routerLink="/gestione/aliquote-iva/nuova" data-testid="nuovo">Nuova aliquota</ion-button>
        <ion-button fill="outline" routerLink="/gestione/importa/aliquote-iva" data-testid="importa-excel">
          Importa da Excel
        </ion-button>
      }
      <app-elenco
        [colonne]="colonne"
        [carica]="carica"
        [collegamento]="collegamento"
        [riattivabile]="azienda.amministratore()"
        (riattiva)="riattiva($event)"
      />
    </ion-content>
  `,
})
export class AliquoteIvaPage implements ViewWillEnter {
  private readonly api = inject(ArticoliService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly elenco = viewChild.required<ElencoComponent<AliquotaIva>>(ElencoComponent);

  readonly colonne: Colonna<AliquotaIva>[] = [
    { chiave: 'codice', titolo: 'Codice', valore: (a) => a.codice, ordinabile: true },
    { chiave: 'descrizione', titolo: 'Descrizione', valore: (a) => a.descrizione, ordinabile: true },
    { chiave: 'percentuale', titolo: '%', valore: (a) => a.percentuale.toLocaleString('it-IT'), ordinabile: true },
    { chiave: 'natura', titolo: 'Natura', valore: (a) => a.natura ?? '' },
    { chiave: 'predefinita', titolo: 'Predefinita', valore: (a) => (a.predefinita ? 'Sì' : '') },
  ];
  readonly carica = (q: QueryElenco) => this.api.aliquote(q);
  readonly collegamento = (a: AliquotaIva) => ['/gestione/aliquote-iva', a.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(a: AliquotaIva): Promise<void> {
    try {
      await this.api.salvaAliquota({ ...a, attivo: true }, a.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
