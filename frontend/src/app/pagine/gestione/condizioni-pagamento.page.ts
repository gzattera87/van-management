import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBackButton, IonButton, IonButtons, IonContent, type ViewWillEnter } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import type { QueryElenco } from '../../core/modelli';
import { PagamentiService, type CondizionePagamento } from '../../core/pagamenti.service';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-condizioni-pagamento',
  imports: [IonContent, IonButtons, IonBackButton, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <ion-buttons>
        <ion-back-button defaultHref="/gestione/configurazione" text="Configurazione" />
      </ion-buttons>
      <h1>Condizioni di pagamento</h1>
      @if (azienda.amministratore()) {
        <ion-button routerLink="/gestione/condizioni-pagamento/nuova" data-testid="nuovo">Nuova condizione</ion-button>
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
export class CondizioniPagamentoPage implements ViewWillEnter {
  private readonly api = inject(PagamentiService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly elenco = viewChild.required<ElencoComponent<CondizionePagamento>>(ElencoComponent);

  readonly colonne: Colonna<CondizionePagamento>[] = [
    { chiave: 'nome', titolo: 'Nome', valore: (c) => c.nome, ordinabile: true },
    { chiave: 'descrizione', titolo: 'Descrizione', valore: (c) => c.descrizione ?? '' },
    { chiave: 'rate', titolo: 'Rate', valore: (c) => String(c.rate.length) },
    { chiave: 'predefinita', titolo: 'Predefinita', valore: (c) => (c.predefinita ? 'Sì' : '') },
  ];
  readonly carica = (q: QueryElenco) => this.api.condizioni(q);
  readonly collegamento = (c: CondizionePagamento) => ['/gestione/condizioni-pagamento', c.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(c: CondizionePagamento): Promise<void> {
    try {
      await this.api.salvaCondizione({ ...c, attivo: true }, c.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
