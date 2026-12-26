import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBackButton, IonButton, IonButtons, IonContent, type ViewWillEnter } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import type { QueryElenco } from '../../core/modelli';
import { CODICI_PAGAMENTO, PagamentiService, type ModalitaPagamento } from '../../core/pagamenti.service';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-modalita-pagamento',
  imports: [IonContent, IonButtons, IonBackButton, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <ion-buttons>
        <ion-back-button defaultHref="/gestione/configurazione" text="Configurazione" />
      </ion-buttons>
      <h1>Modalità di pagamento</h1>
      @if (azienda.amministratore()) {
        <ion-button routerLink="/gestione/modalita-pagamento/nuova" data-testid="nuovo">Nuova modalità</ion-button>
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
export class ModalitaPagamentoPage implements ViewWillEnter {
  private readonly api = inject(PagamentiService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly elenco = viewChild.required<ElencoComponent<ModalitaPagamento>>(ElencoComponent);

  readonly colonne: Colonna<ModalitaPagamento>[] = [
    { chiave: 'nome', titolo: 'Nome', valore: (m) => m.nome, ordinabile: true },
    {
      chiave: 'codice',
      titolo: 'Codice',
      valore: (m) => `${m.codice} ${CODICI_PAGAMENTO[m.codice] ?? ''}`,
      ordinabile: true,
    },
    { chiave: 'predefinita', titolo: 'Predefinita', valore: (m) => (m.predefinita ? 'Sì' : '') },
  ];
  readonly carica = (q: QueryElenco) => this.api.modalita(q);
  readonly collegamento = (m: ModalitaPagamento) => ['/gestione/modalita-pagamento', m.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(m: ModalitaPagamento): Promise<void> {
    try {
      await this.api.salvaModalita({ ...m, attivo: true }, m.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
