import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBackButton, IonButton, IonButtons, IonContent, type ViewWillEnter } from '@ionic/angular';

import { ArticoliService } from '../../core/articoli.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { euro } from '../../core/formati';
import type { QueryElenco, TipoLavorazione } from '../../core/modelli';
import type { Colonna } from '../../shared/elenco/elenco.component';
import { ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-tipi-lavorazione',
  imports: [IonContent, IonButtons, IonBackButton, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <ion-buttons>
        <ion-back-button defaultHref="/gestione/configurazione" text="Configurazione" />
      </ion-buttons>
      <h1>Tipi di lavorazione</h1>
      @if (azienda.amministratore()) {
        <ion-button routerLink="/gestione/tipi-lavorazione/nuovo" data-testid="nuovo">Nuova lavorazione</ion-button>
        <ion-button fill="outline" routerLink="/gestione/importa/tipi-lavorazione" data-testid="importa-excel">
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
export class TipiLavorazionePage implements ViewWillEnter {
  private readonly api = inject(ArticoliService);
  readonly azienda = inject(AziendaCorrenteService);
  private readonly elenco = viewChild.required<ElencoComponent<TipoLavorazione>>(ElencoComponent);

  readonly colonne: Colonna<TipoLavorazione>[] = [
    { chiave: 'nome', titolo: 'Nome', valore: (l) => l.nome, ordinabile: true },
    { chiave: 'tariffaOraria', titolo: 'Tariffa oraria', valore: (l) => euro(l.tariffaOraria), ordinabile: true },
    { chiave: 'costo', titolo: 'Costo standard', valore: (l) => euro(l.costoOrarioStandard) },
    { chiave: 'ordine', titolo: 'Ordine', valore: (l) => String(l.ordine), ordinabile: true },
  ];
  readonly carica = (q: QueryElenco) => this.api.lavorazioni(q);
  readonly collegamento = (l: TipoLavorazione) => ['/gestione/tipi-lavorazione', l.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(l: TipoLavorazione): Promise<void> {
    try {
      await this.api.salvaLavorazione({ ...l, attivo: true }, l.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
